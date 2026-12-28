using System;
using System.Collections.Generic;
using System.Text;
using Game.Scripts.Contracts;
using Game.Scripts.LocationFloors.External.Data;
using Game.Scripts.LocationFloors.External.View;
using Game.Scripts.LocationScene.Runtime.Data;
using Game.Scripts.LocationScene.Runtime.Interfaces;
using JuicyDI;
using JuicyDI.Attributes;
using UnityEngine;

namespace Game.Scripts.LocationFloors.External.Controllers
{
    /// <summary>
    /// Зоны видимости фоновых эффектов (пыль в воздухе, струйки пыли с потолка, пузыри чёрной жижи -
    /// LocationFloorEffectView): рисуются эффекты зоны, в которой камера, и зон рядом с ней через открытые проходы
    /// (Depth проходов). Зона - комната или коридор (LocationZone), проход - дверь, проём, дыра, пролом, обвал
    /// (LocationZonePassage); и те и другие - дочерние объекты этого. Частицы в поле зрения камеры обрабатываются и
    /// сквозь стены и перекрытия - поэтому эффекты, которых не видно, прячутся.
    ///
    /// Закрыли дверь - эффекты за ней прячутся, когда створка закроется до конца; открыли - появляются сразу и уже
    /// висят в воздухе: спрятанные частицы стоят на паузе, а не начинаются заново.
    ///
    /// Камера ни в одной зоне (в проёме, в стене, на лестнице) - остаётся последняя зона. Пока игрок ещё не в
    /// локации (идёт по переходу, а локация уже грузится) или камера ещё не была ни в одной зоне - зона входа (Entry
    /// Zone). Нужны все этажи (ILocationFloorsService.IsAllFloors - например, обход прогрева шейдеров) или зоны
    /// выключены (Use Zones) - рисуются все эффекты. Какие этажи включены, решает LocationFloorsController, зоны его не
    /// меняют.
    ///
    /// Здесь же следят за порталами отсечения на дверях (LocationZonePassage): за закрытой дверью не рисуется и сама
    /// комната. Порталы работают всегда, от Use Zones не зависят.
    ///
    /// Локацию могут загрузить и без ядра игры (автоподбор графики меряет её в главном меню): тогда порталы и эффекты один
    /// раз ставит ShowAround.
    ///
    /// Зоны и проходы строит по сцене кнопка в инспекторе этого компонента, там же - их проверка. Для проверки в Play
    /// Mode: зоны и проходы видны в окне Scene (зелёные - рисуются и открыты), смена зоны пишется в консоль,
    /// контекстное меню компонента - Log State.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(510)]
    public class LocationZonesController : MonoBehaviour, ILocationPreview, ISequence, IUpdateSequence
    {
        // Камера сдвинулась меньше - зоны заново не ищутся (камера вне всех зон, например на лестнице).
        private const float RescanDistanceSqr = 0.05f * 0.05f;

        [Header("Зоны")]
        [Tooltip("Рисовать фоновые эффекты только в зоне камеры и в зонах рядом. Выключено - рисуются все (сравнить, " +
                 "как было, или для отладки). Можно переключать в Play.")]
        [SerializeField] private bool m_UseZones = true;
        [Tooltip("Через сколько открытых проходов от зоны камеры рисуются эффекты: 1 - зона камеры и соседние, 2 - и " +
                 "соседние соседних, 0 - только зона камеры. Можно менять в Play.")]
        [SerializeField, Min(0)] private int m_Depth = 1;
        [Tooltip("Зона, эффекты которой (и соседних) рисуются, пока игрок ещё не в локации или камера ещё не была ни в " +
                 "одной зоне: например, коридор этажа, на который игрок входит. Пусто - тогда рисуются все эффекты.")]
        [SerializeField] private LocationZone m_EntryZone;

        [Header("Отладка")]
        [Tooltip("Писать в консоль, в какой зоне камера и эффекты каких зон рисуются.")]
        [SerializeField] private bool m_LogZones = true;
        [Tooltip("Показывать зоны и проходы в окне Scene. В Play - всегда: зелёные - зоны, эффекты которых рисуются, и " +
                 "открытые проходы, красные - закрытые двери. Вне Play - когда выбран этот объект.")]
        [SerializeField] private bool m_DrawZones = true;

        [Header("Построение зон (кнопки ниже)")]
        [Tooltip("Корневой объект уровня: в нём ищутся оболочки комнат, двери, дыры и фоновые эффекты.")]
        [SerializeField] private Transform m_LevelRoot;
        [Tooltip("Из каких объектов строятся зоны: имена объектов с оболочкой комнаты (MeshRenderer); * в конце - " +
                 "любое продолжение имени.")]
        [SerializeField] private string[] m_ZoneGeometryNames = { "Room_*", "Corridor", "UtilityRoom" };
        [Tooltip("Комнаты, которые считаются одной зоной: например, коридоры двух этажей, между которыми обвалился пол.")]
        [SerializeField] private List<LocationZoneMerge> m_Merges = new();

        [Inject] private ILocationFloorsService m_FloorsService;
        [Inject] private ILocationSceneService m_LocationService;

        private readonly List<LocationZone> m_Zones = new();
        private readonly Dictionary<LocationZone, int> m_ZoneIndices = new();
        private readonly List<LocationZonePassage> m_Passages = new();
        private readonly List<int> m_PassageZoneA = new();
        private readonly List<int> m_PassageZoneB = new();
        private readonly List<LocationFloorEffectView> m_Effects = new();
        private readonly List<LocationZonePassage> m_ClosingPassages = new();
        private readonly List<int> m_Frontier = new();
        private readonly List<int> m_NextFrontier = new();
        private readonly StringBuilder m_Builder = new(512);

        // Проходы зоны (индекс - зона), зоны эффекта (индекс - эффект).
        private List<int>[] m_ZonePassages = Array.Empty<List<int>>();
        private int[][] m_EffectZones = Array.Empty<int[]>();
        private bool[] m_IsZoneVisible = Array.Empty<bool>();
        private bool[] m_IsZoneVisibleNext = Array.Empty<bool>();
        private bool[] m_IsEffectVisible = Array.Empty<bool>();
        private Transform m_Camera;
        private LocationDefinitionSO m_Location;
        private LocationZonePassage m_ChangedPassage;
        private Vector3 m_MissPosition;
        private int m_CameraZone = -1;
        private int m_LoggedCameraZone = -1;
        private int m_EntryZoneIndex = -1;
        private int m_AppliedDepth = -1;
        private int m_DrawnEffectCount;
        private bool m_HasMissPosition;
        private bool m_IsAllDrawn = true;
        private bool m_IsDirty;
        private bool m_IsStarted;

        /// <summary>
        /// Зона, в которой камера (или последняя, в которой была); null - ещё ни одной.
        /// </summary>
        public LocationZone CameraZone => m_CameraZone >= 0 ? m_Zones[m_CameraZone] : null;

        public int EffectCount => m_Effects.Count;
        public int DrawnEffectCount => m_DrawnEffectCount;

        // Настройки построения зон - для кнопки в инспекторе.
        public Transform LevelRoot => m_LevelRoot;
        public IReadOnlyList<string> ZoneGeometryNames => m_ZoneGeometryNames;
        public IReadOnlyList<LocationZoneMerge> Merges => m_Merges;

        /// <summary>
        /// Эффекты зоны сейчас рисуются.
        /// </summary>
        public bool IsZoneDrawn(LocationZone zone)
        {
            if (m_IsAllDrawn)
            {
                return true;
            }

            return zone != null && m_ZoneIndices.TryGetValue(zone, out int index) && m_IsZoneVisible[index];
        }

        public void ShowAround(Transform viewer)
        {
            m_Camera = viewer;
            MethodInit();
            MethodStart();
        }

        public void MethodInit()
        {
            CollectZones();
            CollectEffects();
        }

        public void MethodStart()
        {
            m_Location = m_LocationService?.Catalog != null
                ? m_LocationService.Catalog.FindLocationByScenePath(gameObject.scene.path)
                : null;

            foreach (var passage in m_Passages)
            {
                passage.StartTracking(OnPassageChanged);
            }

            if (m_Zones.Count == 0)
            {
                Debug.LogWarning("[LocationZones] Нет ни одной зоны - фоновые эффекты рисуются все. Постройте зоны кнопкой " +
                                 "в инспекторе LocationZonesController.", this);
            }
            else if (m_EntryZoneIndex < 0)
            {
                Debug.LogWarning("[LocationZones] Не задана зона входа (Entry Zone): пока камера ещё не была ни в одной " +
                                 "зоне, рисуются все фоновые эффекты.", this);
            }

            m_IsStarted = true;
            CustomUpdate();
        }

        public void CustomUpdate()
        {
            if (!m_IsStarted)
            {
                return;
            }

            // До проверки эффектов: порталу закрывшейся двери нужно закрыться, даже когда рисуются все эффекты.
            UpdateClosingPassages();

            if (IsAllEffectsNeeded(out string reason))
            {
                if (!m_IsAllDrawn)
                {
                    DrawAllEffects(reason);
                }

                return;
            }

            UpdateCameraZone();

            if (m_CameraZone < 0)
            {
                if (!m_IsAllDrawn)
                {
                    DrawAllEffects("камера ещё не была ни в одной зоне, а зона входа не задана");
                }

                return;
            }

            if (m_IsAllDrawn || m_IsDirty || m_AppliedDepth != m_Depth)
            {
                DrawZoneEffects();
            }
        }

        private void CollectZones()
        {
            m_Zones.Clear();
            m_ZoneIndices.Clear();
            m_Passages.Clear();
            m_PassageZoneA.Clear();
            m_PassageZoneB.Clear();

            foreach (var zone in GetComponentsInChildren<LocationZone>(true))
            {
                m_ZoneIndices[zone] = m_Zones.Count;
                m_Zones.Add(zone);
            }

            m_ZonePassages = new List<int>[m_Zones.Count];

            for (int i = 0; i < m_ZonePassages.Length; i++)
            {
                m_ZonePassages[i] = new List<int>(4);
            }

            foreach (var passage in GetComponentsInChildren<LocationZonePassage>(true))
            {
                if (passage.ZoneA == null || passage.ZoneB == null
                    || !m_ZoneIndices.TryGetValue(passage.ZoneA, out int zoneA)
                    || !m_ZoneIndices.TryGetValue(passage.ZoneB, out int zoneB)
                    || zoneA == zoneB)
                {
                    Debug.LogWarning($"[LocationZones] Проход '{passage.name}' не соединяет две разные зоны этого " +
                                     "контроллера - пропущен.", passage);
                    continue;
                }

                m_ZonePassages[zoneA].Add(m_Passages.Count);
                m_ZonePassages[zoneB].Add(m_Passages.Count);
                m_Passages.Add(passage);
                m_PassageZoneA.Add(zoneA);
                m_PassageZoneB.Add(zoneB);
            }

            m_IsZoneVisible = new bool[m_Zones.Count];
            m_IsZoneVisibleNext = new bool[m_Zones.Count];
            m_EntryZoneIndex = m_EntryZone != null && m_ZoneIndices.TryGetValue(m_EntryZone, out int entry) ? entry : -1;
        }

        private void CollectEffects()
        {
            m_Effects.Clear();
            var effectIndices = new Dictionary<LocationFloorEffectView, int>();
            var effectZones = new List<List<int>>();

            for (int zone = 0; zone < m_Zones.Count; zone++)
            {
                foreach (var effect in m_Zones[zone].Effects)
                {
                    if (effect == null)
                    {
                        continue;
                    }

                    if (!effectIndices.TryGetValue(effect, out int index))
                    {
                        index = m_Effects.Count;
                        effectIndices[effect] = index;
                        m_Effects.Add(effect);
                        effectZones.Add(new List<int>(1));
                    }

                    if (!effectZones[index].Contains(zone))
                    {
                        effectZones[index].Add(zone);
                    }
                }
            }

            m_EffectZones = new int[m_Effects.Count][];

            for (int i = 0; i < m_EffectZones.Length; i++)
            {
                m_EffectZones[i] = effectZones[i].ToArray();
            }

            // Пока контроллер ничего не спрятал, рисуются все эффекты - как они стоят в сцене.
            m_IsEffectVisible = new bool[m_Effects.Count];
            Array.Fill(m_IsEffectVisible, true);
            m_DrawnEffectCount = m_Effects.Count;
            m_IsAllDrawn = true;

            WarnAboutEffectsWithoutZone(effectIndices);
        }

        /// <summary>
        /// Эффекты сцены, которых нет ни в одной зоне, рисуются всегда - о них пишется в консоль.
        /// </summary>
        private void WarnAboutEffectsWithoutZone(Dictionary<LocationFloorEffectView, int> effectIndices)
        {
            var outside = new List<string>();
            var effects = new List<LocationFloorEffectView>();

            foreach (var root in gameObject.scene.GetRootGameObjects())
            {
                root.GetComponentsInChildren(true, effects);

                foreach (var effect in effects)
                {
                    if (!effectIndices.ContainsKey(effect))
                    {
                        outside.Add($"'{effect.name}'");
                    }
                }
            }

            if (outside.Count > 0)
            {
                Debug.LogWarning($"[LocationZones] Фоновые эффекты не входят ни в одну зону и рисуются всегда ({outside.Count}): " +
                                 $"{string.Join(", ", outside)}. Постройте зоны заново кнопкой в инспекторе.", this);
            }
        }

        private bool IsAllEffectsNeeded(out string reason)
        {
            if (!m_UseZones)
            {
                reason = "зоны выключены (Use Zones)";
                return true;
            }

            if (m_FloorsService != null && m_FloorsService.IsAllFloors)
            {
                reason = "нужны все этажи";
                return true;
            }

            if (m_Zones.Count == 0)
            {
                reason = "зон нет";
                return true;
            }

            reason = null;
            return false;
        }

        /// <summary>
        /// Створки закрывающихся дверей: закрылась до конца - проход закрыт.
        /// </summary>
        private void UpdateClosingPassages()
        {
            for (int i = m_ClosingPassages.Count - 1; i >= 0; i--)
            {
                var passage = m_ClosingPassages[i];

                if (passage == null || !passage.IsClosing)
                {
                    m_ClosingPassages.RemoveAt(i);
                    continue;
                }

                if (passage.UpdateClosing())
                {
                    m_ClosingPassages.RemoveAt(i);
                    m_ChangedPassage = passage;
                    m_IsDirty = true;
                }
            }
        }

        /// <summary>
        /// Сначала - та же зона, потом соседние, потом все; камера ни в одной зоне - остаётся последняя.
        /// </summary>
        private void UpdateCameraZone()
        {
            if (!IsPlayerInLocation())
            {
                SetCameraZone(m_EntryZoneIndex);
                return;
            }

            var cameraTransform = GetCamera();

            if (cameraTransform != null)
            {
                var position = cameraTransform.position;

                if (m_CameraZone >= 0 && m_Zones[m_CameraZone].Contains(position))
                {
                    return;
                }

                if (!m_HasMissPosition || (position - m_MissPosition).sqrMagnitude > RescanDistanceSqr)
                {
                    int zone = FindZone(position);

                    if (zone >= 0)
                    {
                        m_HasMissPosition = false;
                        SetCameraZone(zone);
                        return;
                    }

                    m_HasMissPosition = true;
                    m_MissPosition = position;
                }
            }

            if (m_CameraZone < 0)
            {
                SetCameraZone(m_EntryZoneIndex);
            }
        }

        private int FindZone(Vector3 position)
        {
            if (m_CameraZone >= 0)
            {
                foreach (int passage in m_ZonePassages[m_CameraZone])
                {
                    int other = GetOtherZone(passage, m_CameraZone);

                    if (m_Zones[other].Contains(position))
                    {
                        return other;
                    }
                }
            }

            for (int i = 0; i < m_Zones.Count; i++)
            {
                if (i != m_CameraZone && m_Zones[i].Contains(position))
                {
                    return i;
                }
            }

            return -1;
        }

        private void SetCameraZone(int zone)
        {
            if (zone != m_CameraZone)
            {
                m_CameraZone = zone;
                m_IsDirty = true;
            }
        }

        private int GetOtherZone(int passage, int zone)
        {
            return m_PassageZoneA[passage] == zone ? m_PassageZoneB[passage] : m_PassageZoneA[passage];
        }

        private void OnPassageChanged(LocationZonePassage passage)
        {
            if (passage.IsClosing && !m_ClosingPassages.Contains(passage))
            {
                m_ClosingPassages.Add(passage);
            }

            m_ChangedPassage = passage;
            m_IsDirty = true;
        }

        private void DrawZoneEffects()
        {
            bool wasAllDrawn = m_IsAllDrawn;
            m_IsAllDrawn = false;
            m_IsDirty = false;
            m_AppliedDepth = m_Depth;

            bool isZoneSetChanged = CollectVisibleZones();
            int switchedCount = ApplyEffectVisibility();

            if (isZoneSetChanged || wasAllDrawn || m_LoggedCameraZone != m_CameraZone)
            {
                LogVisibleZones(switchedCount);
            }

            m_LoggedCameraZone = m_CameraZone;
            m_ChangedPassage = null;
        }

        /// <summary>
        /// Зона камеры и зоны через открытые проходы (Depth проходов). Возвращает, изменился ли набор зон.
        /// </summary>
        private bool CollectVisibleZones()
        {
            Array.Clear(m_IsZoneVisibleNext, 0, m_IsZoneVisibleNext.Length);
            m_IsZoneVisibleNext[m_CameraZone] = true;
            m_Frontier.Clear();
            m_Frontier.Add(m_CameraZone);

            for (int step = 0; step < m_Depth && m_Frontier.Count > 0; step++)
            {
                m_NextFrontier.Clear();

                foreach (int zone in m_Frontier)
                {
                    foreach (int passage in m_ZonePassages[zone])
                    {
                        int other = GetOtherZone(passage, zone);

                        if (!m_IsZoneVisibleNext[other] && m_Passages[passage].IsOpen)
                        {
                            m_IsZoneVisibleNext[other] = true;
                            m_NextFrontier.Add(other);
                        }
                    }
                }

                m_Frontier.Clear();
                m_Frontier.AddRange(m_NextFrontier);
            }

            bool isChanged = false;

            for (int i = 0; i < m_IsZoneVisible.Length; i++)
            {
                if (m_IsZoneVisible[i] != m_IsZoneVisibleNext[i])
                {
                    m_IsZoneVisible[i] = m_IsZoneVisibleNext[i];
                    isChanged = true;
                }
            }

            return isChanged;
        }

        /// <summary>
        /// Прячет и показывает эффекты, видимость которых изменилась. Возвращает, сколько переключено.
        /// </summary>
        private int ApplyEffectVisibility()
        {
            int switchedCount = 0;
            m_DrawnEffectCount = 0;

            for (int effect = 0; effect < m_Effects.Count; effect++)
            {
                bool isVisible = false;

                foreach (int zone in m_EffectZones[effect])
                {
                    if (m_IsZoneVisible[zone])
                    {
                        isVisible = true;
                        break;
                    }
                }

                if (isVisible != m_IsEffectVisible[effect])
                {
                    m_IsEffectVisible[effect] = isVisible;
                    switchedCount++;

                    if (m_Effects[effect] != null)
                    {
                        m_Effects[effect].SetVisible(isVisible);
                    }
                }

                m_DrawnEffectCount += isVisible ? 1 : 0;
            }

            return switchedCount;
        }

        private void DrawAllEffects(string reason)
        {
            m_IsAllDrawn = true;
            int switchedCount = 0;

            for (int effect = 0; effect < m_Effects.Count; effect++)
            {
                if (!m_IsEffectVisible[effect])
                {
                    m_IsEffectVisible[effect] = true;
                    switchedCount++;

                    if (m_Effects[effect] != null)
                    {
                        m_Effects[effect].SetVisible(true);
                    }
                }
            }

            m_DrawnEffectCount = m_Effects.Count;
            m_LoggedCameraZone = -1;
            Log($"рисуются все фоновые эффекты ({m_Effects.Count}, переключено {switchedCount}): {reason}");
        }

        private bool IsPlayerInLocation()
        {
            return m_LocationService == null || m_Location == null || m_LocationService.CurrentLocation.CurrentValue == m_Location;
        }

        private Transform GetCamera()
        {
            if (m_Camera == null)
            {
                var mainCamera = Camera.main;
                m_Camera = mainCamera != null ? mainCamera.transform : null;
            }

            return m_Camera;
        }

        private void LogVisibleZones(int switchedCount)
        {
            if (!m_LogZones)
            {
                return;
            }

            m_Builder.Clear();

            if (m_ChangedPassage != null)
            {
                m_Builder.Append("проход '").Append(m_ChangedPassage.name).Append(m_ChangedPassage.IsOpen ? "' открыт" : "' закрыт")
                    .Append(", ");
            }

            if (!IsPlayerInLocation())
            {
                m_Builder.Append("игрок ещё не в локации - зона входа ");
            }
            else
            {
                m_Builder.Append("камера в зоне ");
            }

            m_Builder.Append(m_Zones[m_CameraZone].name).Append(", рисуются:");
            AppendVisibleZones(m_Builder);
            m_Builder.Append(" - эффектов ").Append(m_DrawnEffectCount).Append(" из ").Append(m_Effects.Count)
                .Append(" (переключено ").Append(switchedCount).Append(')');
            Log(m_Builder.ToString());
        }

        private void AppendVisibleZones(StringBuilder builder)
        {
            for (int i = 0; i < m_IsZoneVisible.Length; i++)
            {
                if (m_IsZoneVisible[i])
                {
                    builder.Append(' ').Append(m_Zones[i].name).Append(',');
                }
            }

            if (builder.Length > 0 && builder[builder.Length - 1] == ',')
            {
                builder.Length--;
            }
        }

        private void Log(string message)
        {
            if (m_LogZones)
            {
                Debug.Log($"[LocationZones] {message}", this);
            }
        }

        [ContextMenu("Log State")]
        private void LogState()
        {
            var builder = new StringBuilder();
            var cameraTransform = GetCamera();
            int doorCount = 0;
            int openCount = 0;

            foreach (var passage in m_Passages)
            {
                doorCount += passage.Door != null ? 1 : 0;
                openCount += passage.IsOpen ? 1 : 0;
            }

            builder.Append("[LocationZones] Камера в зоне: ").Append(CameraZone != null ? CameraZone.name : "нет")
                .Append(" (камера ").Append(cameraTransform != null ? cameraTransform.position.ToString("F2") : "не найдена")
                .Append("), зон ").Append(m_Zones.Count).Append(", проходов ").Append(m_Passages.Count)
                .Append(" (с дверью ").Append(doorCount).Append(", открыто ").Append(openCount)
                .Append(", закрываются ").Append(m_ClosingPassages.Count).Append("), эффектов ").Append(m_Effects.Count)
                .Append(", рисуются ").Append(m_DrawnEffectCount).Append(", глубина ").Append(m_Depth).Append('\n');

            if (m_IsAllDrawn)
            {
                builder.Append("  рисуются все эффекты");
            }
            else
            {
                builder.Append("  рисуются зоны:");
                AppendVisibleZones(builder);
            }

            Debug.Log(builder.ToString(), this);
        }

        private void OnDrawGizmos()
        {
            if (m_DrawZones && Application.isPlaying)
            {
                DrawZonesGizmos();
            }
        }

        private void OnDrawGizmosSelected()
        {
            if (m_DrawZones && !Application.isPlaying)
            {
                DrawZonesGizmos();
            }
        }

        private void DrawZonesGizmos()
        {
            bool isPlaying = Application.isPlaying && m_IsStarted;
            var zones = isPlaying ? m_Zones : new List<LocationZone>(GetComponentsInChildren<LocationZone>(true));
            var passages = isPlaying ? m_Passages : new List<LocationZonePassage>(GetComponentsInChildren<LocationZonePassage>(true));

            foreach (var zone in zones)
            {
                if (zone == null)
                {
                    continue;
                }

                if (!isPlaying)
                {
                    zone.DrawGizmos(new Color(0.3f, 0.85f, 1f, 0.6f));
                }
                else if (IsZoneDrawn(zone))
                {
                    zone.DrawGizmos(new Color(0.2f, 1f, 0.3f));
                }
                else
                {
                    zone.DrawGizmos(new Color(0.6f, 0.6f, 0.6f, 0.25f));
                }
            }

            foreach (var passage in passages)
            {
                if (passage == null)
                {
                    continue;
                }

                if (!isPlaying)
                {
                    passage.DrawGizmos(passage.Door != null ? new Color(1f, 0.6f, 0.1f) : new Color(1f, 0.95f, 0.2f));
                }
                else
                {
                    passage.DrawGizmos(passage.IsOpen ? new Color(0.2f, 1f, 0.3f) : new Color(1f, 0.2f, 0.2f));
                }
            }

            var cameraZone = isPlaying ? CameraZone : null;

            if (cameraZone != null)
            {
                Gizmos.color = new Color(0.2f, 1f, 0.3f, 0.12f);

                foreach (var box in cameraZone.Boxes)
                {
                    Gizmos.DrawCube(box.center, box.size);
                }

#if UNITY_EDITOR
                UnityEditor.Handles.Label(cameraZone.GetCentre(), $"камера: {cameraZone.name}");
#endif
            }
        }
    }
}
