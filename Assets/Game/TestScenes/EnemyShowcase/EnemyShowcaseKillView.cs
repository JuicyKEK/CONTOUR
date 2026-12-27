using System.Collections.Generic;
using Game.Scripts.NPC.Behaviours.HoleFace.View;
using Game.Scripts.NPC.Runtime.Core;
using Game.Scripts.NPC.Runtime.Data;
using Game.Scripts.NPC.Runtime.Interfaces;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.TestScenes.EnemyShowcase
{
    /// <summary>
    /// Единый список анимаций сцены, включая выключенные группы.
    /// Ряды с EnemyShowcaseKillStandIn открываются глазами игрока, остальные — со стороны.
    /// Кнопки панели и клавиши меняют один и тот же выбранный ряд. Пока ряд выбран, остальные ряды того же монстра выключены,
    /// и звучит только он (EnemyShowcaseSound).
    /// </summary>
    public class EnemyShowcaseKillView : MonoBehaviour
    {
        private const string Hint = "     Tab / Shift+Tab - клип, PgUp/PgDn - монстр, R - заново, F - затемнение, B - звук, Esc - общий вид, H - спрятать";

        [Tooltip("Камера сцены, которую ставим в глаза игрока.")]
        [SerializeField] private Camera m_Camera;

        [SerializeField] private float m_FieldOfView = 60f;
        [SerializeField] private float m_NearClipPlane = 0.02f;

        [Tooltip("За сколько секунд экран темнеет - как у бота в игре (NpcController, «Сколько секунд экран темнеет перед загрузкой»).")]
        [SerializeField, Min(0.01f)] private float m_FadeDuration = 1.2f;

        [Header("Строка")]
        [Tooltip("Строка целиком (H прячет её, затемнение остаётся).")]
        [SerializeField] private GameObject m_Panel;
        [SerializeField] private UnityEngine.UI.Button m_MonsterPrevButton;
        [SerializeField] private UnityEngine.UI.Button m_MonsterNextButton;
        [SerializeField] private TMP_Text m_MonsterLabel;
        [SerializeField] private UnityEngine.UI.Button m_KillPrevButton;
        [SerializeField] private UnityEngine.UI.Button m_KillNextButton;
        [SerializeField] private TMP_Text m_KillLabel;
        [SerializeField] private UnityEngine.UI.Button m_PlayButton;
        [SerializeField] private TMP_Text m_PlayButtonLabel;
        [SerializeField] private UnityEngine.UI.Button m_FadeButton;
        [SerializeField] private TMP_Text m_FadeButtonLabel;
        [Tooltip("Звук ряда: как в игре или предложенный вариант (B). Без вариантов у ряда кнопка неактивна.")]
        [SerializeField] private UnityEngine.UI.Button m_SoundButton;
        [SerializeField] private TMP_Text m_SoundButtonLabel;
        [SerializeField] private UnityEngine.UI.Button m_BackButton;
        [SerializeField] private TMP_Text m_Status;
        [Tooltip("Чёрный экран во весь кадр - затемнение, как в игре.")]
        [SerializeField] private UnityEngine.UI.Image m_Fade;

        [Tooltip("Экран удара в глаза - игровой EyeStabScreenView без бота (его слой ниже строки и затемнения, как в игре ниже " +
                 "затемнения смерти). Данные - из профиля монстра ряда (INpcKillScreenEffect), только глазами игрока и при " +
                 "включённом затемнении. Пусто - экран не меняется.")]
        [SerializeField] private EyeStabScreenView m_EyeStab;

        private readonly List<EnemyShowcaseClip> m_Rows = new();
        private readonly Dictionary<EnemyShowcaseClip, EnemyShowcaseKillStandIn> m_Kills = new();
        private EnemyShowcaseKillStandIn m_Partner;
        private bool m_FirstPerson;
        private float m_Yaw;
        private float m_Pitch;
        private float m_Zoom;
        private Bounds m_ModelBounds;
        private readonly List<string> m_Monsters = new();
        // Объекты, включённые и выключенные ради выбранного ряда, и какими они были.
        private readonly List<(GameObject Target, bool WasActive)> m_Switched = new();
        private EnemyShowcaseSound m_Sound; // звук выбранного ряда (null - звука у ряда нет)
        private int m_Cursor;              // выбранный ряд (показан в строке)
        private bool m_IsViewing;          // камера показывает выбранный ряд
        private bool m_IsFadeOn = true;
        private bool m_HasKill;
        private NpcKillClip m_Kill;
        private UnityEngine.UI.RawImage m_Vignette;
        private UnityEngine.UI.RawImage m_Picture;
        private Vector3 m_HomePosition;
        private Quaternion m_HomeRotation;
        private float m_HomeFieldOfView;
        private float m_HomeNearClipPlane;
        private float m_HomeFarClipPlane;
        private EnemyShowcaseClip m_ReplayRow;      // ряд, на чьи запуски сначала подписан экран удара
        private NpcKillScreenEffect m_ScreenEffect;
        private bool m_HasScreenEffect;
        private bool m_IsScreenEffectOn;

        private void Start()
        {
            if (m_Camera == null)
            {
                m_Camera = Camera.main;
            }

            foreach (var standIn in FindObjectsByType<EnemyShowcaseKillStandIn>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (standIn.gameObject.scene == gameObject.scene && standIn.Clip != null)
                {
                    m_Kills[standIn.Clip] = standIn;
                }
            }

            foreach (var clip in FindObjectsByType<EnemyShowcaseClip>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (clip.gameObject.scene == gameObject.scene)
                {
                    m_Rows.Add(clip);
                }
            }

            // Убийства остаются в начале списка каждого монстра в прежнем порядке.
            m_Rows.Sort((a, b) =>
            {
                int group = string.CompareOrdinal(Monster(a), Monster(b));
                if (group != 0)
                {
                    return group;
                }

                int priority = m_Kills.ContainsKey(b).CompareTo(m_Kills.ContainsKey(a));
                return priority != 0 ? priority : string.CompareOrdinal(a.State, b.State);
            });

            foreach (var row in m_Rows)
            {
                if (!m_Monsters.Contains(Monster(row)))
                {
                    m_Monsters.Add(Monster(row));
                }
            }

            m_MonsterPrevButton.onClick.AddListener(() => StepMonster(-1));
            m_MonsterNextButton.onClick.AddListener(() => StepMonster(1));
            m_KillPrevButton.onClick.AddListener(() => StepClip(-1));
            m_KillNextButton.onClick.AddListener(() => StepClip(1));
            m_PlayButton.onClick.AddListener(Play);
            m_FadeButton.onClick.AddListener(ToggleFade);
            m_BackButton.onClick.AddListener(Back);

            if (m_SoundButton != null)
            {
                m_SoundButton.onClick.AddListener(ToggleSound);
            }

            int fadeIndex = m_Fade.rectTransform.GetSiblingIndex();
            m_Picture = CreateLayer("Picture", fadeIndex + 1);
            m_Vignette = CreateLayer("Vignette", fadeIndex);
            SetFadeAlpha(0f);
            Refresh();
        }

        private void Update()
        {
            var keyboard = Keyboard.current;

            if (keyboard == null || m_Rows.Count == 0)
            {
                return;
            }

            if (keyboard.tabKey.wasPressedThisFrame)
            {
                StepClip(keyboard.shiftKey.isPressed ? -1 : 1);
            }
            else if (keyboard.pageDownKey.wasPressedThisFrame)
            {
                StepMonster(1);
            }
            else if (keyboard.pageUpKey.wasPressedThisFrame)
            {
                StepMonster(-1);
            }
            else if (keyboard.rKey.wasPressedThisFrame)
            {
                Play();
            }
            else if (keyboard.fKey.wasPressedThisFrame)
            {
                ToggleFade();
            }
            else if (keyboard.bKey.wasPressedThisFrame)
            {
                ToggleSound();
            }
            else if (keyboard.vKey.wasPressedThisFrame && m_IsViewing && m_Partner != null)
            {
                SetView(!m_FirstPerson);
            }
            else if (keyboard.escapeKey.wasPressedThisFrame)
            {
                Back();
            }
            else if (keyboard.hKey.wasPressedThisFrame && m_Panel != null)
            {
                m_Panel.SetActive(!m_Panel.activeSelf);
            }
        }

        private void LateUpdate()
        {
            if (!m_IsViewing)
            {
                return;
            }

            var row = m_Rows[m_Cursor];

            var info = row.Animator.GetCurrentAnimatorStateInfo(0);
            float progress = info.loop ? Mathf.Repeat(info.normalizedTime, 1f) : Mathf.Clamp01(info.normalizedTime);
            float length = info.IsName(row.State) ? info.length : 0f;
            float time = progress * length;
            if (!m_FirstPerson)
            {
                ShowSide(row, progress);
            }
            else if (m_Partner.Eye != null)
            {
                m_Camera.transform.SetPositionAndRotation(m_Partner.Eye.position, m_Partner.Eye.rotation);
            }

            // Как в игре: затемнение по кривой убийства (игрок задыхается) до FadeAt, с FadeAt - экран темнеет до конца.
            float darkness = m_Kill.Darkness != null && m_Kill.Darkness.length > 0
                ? Mathf.Clamp01(m_Kill.Darkness.Evaluate(Mathf.Min(time, m_Kill.FadeAt)))
                : 0f;
            float fade = Mathf.Clamp01((time - m_Kill.FadeAt) / m_FadeDuration);
            SetFadeAlpha(m_FirstPerson && m_IsFadeOn && m_HasKill ? Mathf.Lerp(darkness, 1f, fade) : 0f);
            float vignette = m_Kill.Vignette != null && m_Kill.Vignette.length > 0
                ? m_Kill.Vignette.Evaluate(Mathf.Min(time, m_Kill.FadeAt))
                : 0f;
            NpcScreenFade.SetVignette(m_Vignette, m_FirstPerson && m_IsFadeOn && m_HasKill ? vignette : 0f);
            if (m_FirstPerson && m_IsFadeOn && m_HasKill && info.IsName(row.State))
            {
                NpcScreenFade.SetPicture(m_Picture, m_Kill.Picture, time);
            }

            UpdateScreenEffect(info.IsName(row.State), time);
            string cameraHint = m_Partner != null ? "   V - ракурс" : "";
            string sound = m_Sound != null ? m_Sound.Status : "звука нет";
            m_Status.text = $"{time:F1} / {length:F1} c" + (m_HasKill ? $",  затемнение с {m_Kill.FadeAt:F1} c" : "") + $",  {sound}" +
                            cameraHint + Hint;
        }

        /// <summary>Показать ряд и начать его анимацию сначала.</summary>
        public void Select(int index)
        {
            if (index < 0 || index >= m_Rows.Count)
            {
                return;
            }

            if (!m_IsViewing)
            {
                m_HomePosition = m_Camera.transform.position;
                m_HomeRotation = m_Camera.transform.rotation;
                m_HomeFieldOfView = m_Camera.fieldOfView;
                m_HomeNearClipPlane = m_Camera.nearClipPlane;
                m_HomeFarClipPlane = m_Camera.farClipPlane;
            }
            else
            {
                m_Partner?.SetVisible(true);
            }

            m_Sound?.Stop();
            RestoreSwitched();
            m_Cursor = index;
            m_IsViewing = true;
            var row = m_Rows[index];
            m_Kills.TryGetValue(row, out m_Partner);
            HideOtherRows(row);
            Activate(row.transform);
            if (m_Partner != null)
            {
                Activate(m_Partner.transform);
            }
            m_Kill = default;
            m_HasKill = m_Partner != null && m_Partner.TryGetKill(out m_Kill);
            SetScreenEffectRow(row);
            m_Yaw = m_Partner == null ? 18f : 70f;
            m_Pitch = 9f;
            m_Zoom = 1f;
            m_ModelBounds = default;
            SetView(m_Partner != null);
            row.TryGetComponent(out m_Sound);
            Play();
            Refresh();
        }

        /// <summary>Следующая или предыдущая анимация того же монстра.</summary>
        private void StepClip(int direction)
        {
            if (m_Rows.Count == 0)
            {
                return;
            }

            if (!m_IsViewing)
            {
                Select(m_Cursor);
                return;
            }

            string monster = Monster(m_Rows[m_Cursor]);
            int i = m_Cursor;

            do
            {
                i = (i + direction + m_Rows.Count) % m_Rows.Count;
            }
            while (Monster(m_Rows[i]) != monster);

            Select(i);
        }

        /// <summary>Первая анимация следующего или предыдущего монстра.</summary>
        private void StepMonster(int direction)
        {
            if (m_Monsters.Count == 0)
            {
                return;
            }

            int current = m_Monsters.IndexOf(Monster(m_Rows[m_Cursor]));
            string target = m_Monsters[(current + direction + m_Monsters.Count) % m_Monsters.Count];
            Select(m_Rows.FindIndex(r => Monster(r) == target));
        }

        private void Play()
        {
            if (m_IsViewing)
            {
                m_Sound?.Begin();
                m_Rows[m_Cursor].Replay();
            }
            else if (m_Rows.Count > 0)
            {
                Select(m_Cursor);
            }
        }

        private void ToggleFade()
        {
            m_IsFadeOn = !m_IsFadeOn;
            Refresh();
        }

        /// <summary>Звук ряда по кругу: как в игре, предложенные варианты. Ряд запускается заново.</summary>
        private void ToggleSound()
        {
            if (!m_IsViewing || m_Sound == null || !m_Sound.HasVariants)
            {
                return;
            }

            m_Sound.NextVariant();
            Play();
            Refresh();
        }

        private void Back()
        {
            if (!m_IsViewing)
            {
                return;
            }

            m_Partner?.SetVisible(true);
            m_Sound?.Stop();
            m_Sound = null;
            RestoreSwitched();
            m_IsViewing = false;
            SetScreenEffectRow(null);
            m_Camera.transform.SetPositionAndRotation(m_HomePosition, m_HomeRotation);
            m_Camera.fieldOfView = m_HomeFieldOfView;
            m_Camera.nearClipPlane = m_HomeNearClipPlane;
            m_Camera.farClipPlane = m_HomeFarClipPlane;
            SetFadeAlpha(0f);
            Refresh();
        }

        private void Refresh()
        {
            if (m_Rows.Count == 0)
            {
                m_MonsterLabel.text = "-";
                m_KillLabel.text = "-";
                m_Status.text = "В сцене нет анимаций.";
                return;
            }

            var row = m_Rows[m_Cursor];
            string monster = Monster(row);
            int count = 0;
            int number = 0;

            foreach (var r in m_Rows)
            {
                if (Monster(r) == monster)
                {
                    count++;

                    if (r == row)
                    {
                        number = count;
                    }
                }
            }

            m_MonsterLabel.text = $"{monster}  {m_Monsters.IndexOf(monster) + 1}/{m_Monsters.Count}";
            m_KillLabel.text = $"{row.State}  {number}/{count}";
            m_PlayButtonLabel.text = m_IsViewing ? "Заново (R)" : "Смотреть (R)";
            m_FadeButtonLabel.text = m_IsFadeOn ? "Затемнение: вкл (F)" : "Затемнение: выкл (F)";
            RefreshSoundButton();

            if (!m_IsViewing)
            {
                m_Status.text = "Выберите анимацию." + Hint;
            }
        }

        private void RefreshSoundButton()
        {
            if (m_SoundButton == null)
            {
                return;
            }

            bool hasVariants = m_Sound != null && m_Sound.HasVariants;
            m_SoundButton.interactable = hasVariants;

            if (m_SoundButtonLabel != null)
            {
                m_SoundButtonLabel.text = hasVariants ? $"Звук: {m_Sound.Source} (B)" : "Звук: вариантов нет";
            }
        }

        /// <summary>Включить выключенные объекты над рядом (его группу), запомнив их.</summary>
        private void Activate(Transform row)
        {
            for (var t = row; t != null; t = t.parent)
            {
                Switch(t.gameObject, true);
            }
        }

        /// <summary>
        /// Выключить остальные ряды того же монстра, запомнив их: их анимации и звук не мешают выбранному. Общие предметы
        /// группы (цель взгляда, вещи вокруг) - не ряды, они остаются.
        /// </summary>
        private void HideOtherRows(EnemyShowcaseClip selected)
        {
            var group = Group(selected);

            foreach (var row in m_Rows)
            {
                if (row == selected || Group(row) != group || row.transform == group)
                {
                    continue;
                }

                // Ряд целиком - объект в группе: монстр вместе со своим игроком, дверью, столом и подписью.
                var root = row.transform;

                while (root.parent != group)
                {
                    root = root.parent;
                }

                bool isShared = selected.transform.IsChildOf(root) || (m_Partner != null && m_Partner.transform.IsChildOf(root));

                if (!isShared)
                {
                    Switch(root.gameObject, false);
                }
            }
        }

        private void Switch(GameObject target, bool isActive)
        {
            if (target.activeSelf != isActive)
            {
                m_Switched.Add((target, target.activeSelf));
                target.SetActive(isActive);
            }
        }

        // В обратном порядке: сначала гаснет группа, потом возвращаются её ряды - выключенной группе они не мелькают.
        private void RestoreSwitched()
        {
            for (int i = m_Switched.Count - 1; i >= 0; i--)
            {
                if (m_Switched[i].Target != null)
                {
                    m_Switched[i].Target.SetActive(m_Switched[i].WasActive);
                }
            }

            m_Switched.Clear();
        }

        private static string Monster(EnemyShowcaseClip row)
        {
            return Group(row).name;
        }

        private static Transform Group(EnemyShowcaseClip row)
        {
            // В сцене названия моделей иногда содержат суффикс клипа. Группа у них общая.
            var group = row.transform;
            while (group.parent != null && group.parent.parent != null)
            {
                group = group.parent;
            }

            return group;
        }

        private void SetView(bool firstPerson)
        {
            m_FirstPerson = firstPerson;
            m_Partner?.SetVisible(!firstPerson);
            m_Camera.fieldOfView = firstPerson ? m_FieldOfView : 40f;
            m_Camera.nearClipPlane = m_NearClipPlane;
            m_Camera.farClipPlane = firstPerson ? Mathf.Min(5f, m_HomeFarClipPlane) : m_HomeFarClipPlane;
            SetFadeAlpha(0f);
        }

        private void ShowSide(EnemyShowcaseClip row, float progress)
        {
            var mouse = Mouse.current;
            if (mouse != null)
            {
                if (mouse.rightButton.isPressed)
                {
                    Vector2 delta = mouse.delta.ReadValue();
                    m_Yaw += delta.x * 0.25f;
                    m_Pitch = Mathf.Clamp(m_Pitch - delta.y * 0.25f, -80f, 80f);
                }
                m_Zoom = Mathf.Clamp(m_Zoom * Mathf.Exp(-mouse.scroll.ReadValue().y * 0.001f), 0.18f, 1.8f);
            }

            var frame = row.Frame(progress);
            if (frame.size == Vector3.zero)
            {
                if (m_ModelBounds.size == Vector3.zero)
                {
                    m_ModelBounds = Measure(row.transform);
                }
                frame = m_ModelBounds;
            }

            var center = row.transform.TransformPoint(frame.center);
            var size = Vector3.Scale(row.transform.lossyScale, frame.extents);
            float distance = Mathf.Max(size.y, size.x / m_Camera.aspect) * 3.3f + size.z;
            m_Camera.farClipPlane = Mathf.Max(2f, m_Zoom * distance + size.magnitude + 0.5f);
            var rotation = Quaternion.Euler(m_Pitch, 180f + m_Yaw, 0f);
            m_Camera.transform.SetPositionAndRotation(center - rotation * Vector3.forward * (m_Zoom * distance), rotation);
        }

        private static Bounds Measure(Transform root)
        {
            var bounds = new Bounds();
            foreach (var renderer in root.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                var mesh = new Mesh();
                renderer.BakeMesh(mesh);
                mesh.RecalculateBounds();
                var local = mesh.bounds;
                Destroy(mesh);
                for (int i = 0; i < 8; i++)
                {
                    var sign = new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1);
                    var point = renderer.transform.TransformPoint(local.center + Vector3.Scale(sign, local.extents));
                    bounds.Encapsulate(root.InverseTransformPoint(point));
                }
            }
            return bounds.size.sqrMagnitude > 0.01f ? bounds : new Bounds(Vector3.up, Vector3.one * 2f);
        }

        // Экран удара ряда row (null - нет ряда): данные из профиля его монстра; каждый запуск ряда сначала убирает экран, его
        // заново запускает UpdateScreenEffect с текущей секунды анимации.
        private void SetScreenEffectRow(EnemyShowcaseClip row)
        {
            if (m_ReplayRow != null)
            {
                m_ReplayRow.Replayed -= HideScreenEffect;
            }

            m_ReplayRow = row;
            m_ScreenEffect = default;
            m_HasScreenEffect = false;

            if (row != null && m_EyeStab != null && m_Partner != null && m_Partner.Profile is INpcKillScreenEffect screen &&
                screen.KillScreenEffect.IsSet && screen.KillScreenEffect.AnimatorState == row.State)
            {
                m_ScreenEffect = screen.KillScreenEffect;
                m_HasScreenEffect = true;
            }

            if (m_ReplayRow != null)
            {
                m_ReplayRow.Replayed += HideScreenEffect;
            }

            HideScreenEffect();
        }

        // Как в игре: эффект с секунды анимации; виден только глазами игрока при включённом затемнении (F, V, Esc его убирают).
        private void UpdateScreenEffect(bool isInState, float time)
        {
            bool isWanted = m_HasScreenEffect && m_FirstPerson && m_IsFadeOn && isInState;

            if (isWanted && !m_IsScreenEffectOn)
            {
                m_EyeStab.Play(m_ScreenEffect, time);
                m_IsScreenEffectOn = true;
            }
            else if (!isWanted && m_IsScreenEffectOn)
            {
                HideScreenEffect();
            }

            // В игре слой ведёт цикл обновления JuicyDI, здесь его нет.
            if (m_IsScreenEffectOn)
            {
                m_EyeStab.CustomUpdate();
            }
        }

        private void HideScreenEffect()
        {
            m_IsScreenEffectOn = false;

            if (m_EyeStab != null)
            {
                m_EyeStab.Hide();
            }
        }

        private void SetFadeAlpha(float alpha)
        {
            var color = m_Fade.color;
            color.a = alpha;
            m_Fade.color = color;

            if (alpha <= 0f)
            {
                NpcScreenFade.SetVignette(m_Vignette, 0f);
                NpcScreenFade.SetPicture(m_Picture, default, 0f);
            }
        }

        /// <summary>
        /// Слой размером с чёрный экран на месте index среди его соседей: виньетка удушья - под ним, картинка убийства - над ним
        /// (как в игре, NpcScreenFade).
        /// </summary>
        private UnityEngine.UI.RawImage CreateLayer(string layerName, int index)
        {
            var go = new GameObject(layerName, typeof(RectTransform), typeof(UnityEngine.UI.RawImage));
            var rect = (RectTransform)go.transform;
            var fadeRect = m_Fade.rectTransform;
            rect.SetParent(fadeRect.parent, false);
            rect.SetSiblingIndex(index);
            rect.anchorMin = fadeRect.anchorMin;
            rect.anchorMax = fadeRect.anchorMax;
            rect.pivot = fadeRect.pivot;
            rect.offsetMin = fadeRect.offsetMin;
            rect.offsetMax = fadeRect.offsetMax;
            var image = go.GetComponent<UnityEngine.UI.RawImage>();
            image.raycastTarget = false;
            image.enabled = false;
            return image;
        }
    }
}
