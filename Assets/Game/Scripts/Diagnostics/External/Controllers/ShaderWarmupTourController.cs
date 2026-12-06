using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using AZE.AdvancedFirstPerson;
using Cysharp.Threading.Tasks;
using GBS;
using GBS.Save;
using Game.Scripts.InfectionZone.External.View;
using Game.Scripts.InfectionZone.Runtime.Controllers;
using Game.Scripts.InfectionZone.Runtime.Interfaces;
using Game.Scripts.Lantern;
using Game.Scripts.LocationFloors.Runtime.Interfaces;
using Game.Scripts.LocationScene.External.Controllers;
using Game.Scripts.LocationScene.Runtime.Controllers;
using Game.Scripts.LocationScene.Runtime.Data;
using Game.Scripts.LocationScene.Runtime.Interfaces;
using Game.Scripts.NPC.Runtime.Controllers;
using Game.Scripts.NPC.Runtime.Interfaces;
using Game.Scripts.Utilities.Save;
using JuicyDI;
using JuicyDI.Attributes;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.SceneManagement;
using Debug = UnityEngine.Debug;

namespace Game.Scripts.Diagnostics.External.Controllers
{
    /// <summary>
    /// Автоматический обход игры для записи прогрева шейдеров (см. ShaderWarmupController): игра сама показывает
    /// всё, что может увидеть игрок, чтобы запись (-traceShaders) собрала все состояния шейдеров. Запуск билда:
    /// CONTOUR.exe -traceShaders -warmupTour - главное меню сразу запускает игру, обход проходит, сохраняет запись и
    /// закрывает игру.
    /// В редакторе - меню UnityDev/Shaders/Warmup Tour (обход в Play, запись в редакторе не идёт).
    ///
    /// Что делает обход:
    ///  - по очереди делает текущей каждую локацию каталога, до которой можно дойти переходами, - так же, как игрок,
    ///    через триггеры переходов (ILocationSceneService.PlayerTouchedGate);
    ///  - в каждой загруженной сцене локации и её переходов ставит сетку точек обзора: лучи сверху вниз находят все
    ///    полы (все этажи), точки, где игрок не помещается или задел бы триггер перехода или сюжета, пропускаются;
    ///    на каждой точке игрок смотрит в 4 стороны, вверх и вниз, на части точек - ещё и с высоты приседа, фонарь
    ///    по очереди выключен, включён, включён в быстром режиме;
    ///  - этажи, которые включаются по мере движения игрока (ILocationFloorsService): пока ищутся точки обзора и пока
    ///    идёт заражение, включены все этажи; на каждой точке обзора игрок осматривается, только когда этажи вокруг
    ///    него включились целиком;
    ///  - заражение: зоны проходят через диапазоны всех InfectionRangeObject (объекты появляются, на каждый смотрим
    ///    и на глазах плавим), затем на максимуме открываются все аномалии - каждая плавится на глазах, каждое гнездо
    ///    разрастается на глазах; в конце зоны возвращаются к прежним уровням.
    /// Боты на время обхода выключены (никого не ловят), звук выключен, кадры не ограничены, игра идёт и без фокуса
    /// окна (можно свернуть). Сохранения на время
    /// обхода читаются и пишутся в отдельную папку (ShaderWarmup/TourSaves) - сохранения игрока не трогаются, а игра
    /// начинается как новая. Без аргумента и без меню компонент ничего не делает.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(400)]
    public class ShaderWarmupTourController : MonoBehaviour, ISequence
    {
        public const string TourArgument = "-warmupTour";
        public const string EditorRequestKey = "ShaderWarmupTour.Requested";

        private const string LogPrefix = "[ShaderWarmupTour] ";
        private const string PlayerTag = "Player";
        private const int TourCameraPriority = 1000000;
        private const int MaxFloorsPerColumn = 64;
        private const int MaxLineOfSightChecks = 24;
        private const float FloorStepDown = 0.02f;
        private const float StandClearance = 0.1f;
        private const float TeleportLift = 0.05f;
        private const float LoadTimeoutSeconds = 180f;
        private const float AnimationTimeoutSeconds = 60f;
        private static readonly float[] s_Yaws = { 0f, 90f, 180f, 270f };

        [Header("Точки обзора")]
        [Tooltip("Шаг сетки точек обзора по локации, метры.")]
        [SerializeField, Min(0.5f)] private float m_GridSpacing = 2.5f;
        [Tooltip("Больше столбцов сетки на одну сцену не ставится: если сетка больше, шаг увеличивается.")]
        [SerializeField, Min(10)] private int m_MaxColumnsPerScene = 4000;
        [Tooltip("Сколько кадров камера смотрит в каждую сторону.")]
        [SerializeField, Min(1)] private int m_FramesPerView = 2;
        [Tooltip("Наклон камеры при взгляде вверх, градусы.")]
        [SerializeField, Range(30f, 89f)] private float m_LookUpPitch = 75f;
        [Tooltip("Наклон камеры при взгляде вниз, градусы.")]
        [SerializeField, Range(30f, 75f)] private float m_LookDownPitch = 70f;
        [Tooltip("На каждой какой точке дополнительно смотреть в 4 стороны с высоты приседа. 0 - никогда.")]
        [SerializeField, Min(0)] private int m_CrouchEvery = 6;
        [Tooltip("На точках обзора по очереди выключать фонарь игрока, включать и включать в быстром режиме.")]
        [SerializeField] private bool m_CycleLantern = true;
        [Tooltip("Пропускать точки, где игрок задел бы сюжетный триггер (StoryTriggerZone): иначе обход запускал бы " +
                 "сюжетные события. Триггеры переходов между локациями пропускаются всегда.")]
        [SerializeField] private bool m_SkipStoryTriggers = true;

        [Header("Заражение")]
        [Tooltip("Смотреть на каждое плавление и разрастание до конца. Выключено - смотреть Look At Seconds, " +
                 "а анимации доигрывают без камеры.")]
        [SerializeField] private bool m_WatchAnimationsToEnd = true;
        [Tooltip("Сколько секунд смотреть на объект, если не до конца анимации.")]
        [SerializeField, Min(0.05f)] private float m_LookAtSeconds = 0.5f;
        [Tooltip("Дальше этого (м) точки обзора для взгляда на объект заражения не берутся.")]
        [SerializeField, Min(1f)] private float m_LookAtMaxDistance = 12f;

        [Header("Прогон")]
        [Tooltip("Выключить звук на время обхода.")]
        [SerializeField] private bool m_MuteAudio = true;
        [Tooltip("Снять ограничение частоты кадров (targetFrameRate, VSync) - обход идёт быстрее.")]
        [SerializeField] private bool m_UnlockFrameRate = true;
        [Tooltip("Писать в лог ход обхода через каждые столько точек обзора.")]
        [SerializeField, Min(1)] private int m_ProgressEvery = 50;

        [Inject] private ILocationSceneService m_LocationService;
        [Inject] private IPlayerLocator m_PlayerLocator;

        private static bool s_IsRequested;
        private static bool s_IsTourStarted;

        // Точки обзора загруженных сцен локаций и переходов (ключ - путь сцены).
        private readonly Dictionary<string, List<Vector3>> m_Viewpoints = new();
        private readonly HashSet<string> m_TouredScenes = new();
        private readonly List<string> m_TourScenes = new();
        private readonly List<string> m_Report = new();
        private readonly List<(LocationTransitionDefinitionSO transition, LocationDefinitionSO location)> m_Path = new();
        private readonly List<(float distance, Vector3 point)> m_Candidates = new();
        private readonly List<IInfectionZone> m_Zones = new();
        private readonly List<InfectionRangeObject> m_RangeObjects = new();
        private readonly List<InfectionCleanupMeltView> m_MeltViews = new();
        private readonly List<InfectionSpreadGrowView> m_GrowViews = new();
        // Этажи загруженных сцен, которые включаются по мере движения игрока.
        private readonly List<ILocationFloorsService> m_FloorServices = new();
        private readonly List<ILocationFloorsService> m_SceneFloorServices = new();
        private readonly Collider[] m_Overlaps = new Collider[64];
        private readonly RaycastHit[] m_RayHits = new RaycastHit[32];

        private CancellationTokenSource m_LifetimeCts;
        private Transform m_PlayerRoot;
        private CharacterController m_PlayerBody;
        private PlayerMovementStateMachine m_PlayerMovement;
        private Transform m_CameraTransform;
        private CinemachineCamera m_PlayerCamera;
        private LanternActivationController m_Lantern;
        private int m_PlayerCollisionMask;
        private float m_MinFloorNormalY;
        private float m_StandHeight;
        private float m_EyeHeight;
        private float m_StandCameraLocalY;
        private float m_CrouchCameraLocalY;
        private PrioritySettings m_CameraPriority;
        private float m_AudioVolume;
        private bool m_RunInBackground;
        private int m_RangeLookCount;
        private int m_MeltCount;
        private int m_GrowCount;

        /// <summary>
        /// Обход запрошен на этот запуск игры: аргумент -warmupTour или меню редактора.
        /// </summary>
        public static bool IsRequested => s_IsRequested;

        private static string TourSavesFolder => Path.Combine(Application.persistentDataPath, "ShaderWarmup", "TourSaves");

        /// <summary>
        /// До загрузки первой сцены: сохранения читаются раньше любых бинов (главное меню, стартер ядра), поэтому
        /// папка сохранений подменяется здесь.
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void InitializeRun()
        {
            s_IsTourStarted = false;
            s_IsRequested = Array.IndexOf(Environment.GetCommandLineArgs(), TourArgument) >= 0;

#if UNITY_EDITOR
            // Запрос из меню редактора действует на один запуск Play.
            s_IsRequested |= UnityEditor.SessionState.GetBool(EditorRequestKey, false);
            UnityEditor.SessionState.EraseBool(EditorRequestKey);
#endif

            string savesFolder = s_IsRequested ? TourSavesFolder : null;
            JsonSaveFile.SetFolderOverride(savesFolder);
            GBSSaveSystem.FolderOverride = savesFolder;
            Application.quitting -= DeleteTourSaves;

            if (!s_IsRequested)
            {
                return;
            }

            DeleteTourSaves();
            Application.quitting += DeleteTourSaves;
            Log($"обход запрошен: игра начнётся как новая, сохранения на время обхода - в {savesFolder}, " +
                "сохранения игрока не трогаются");
        }

        public void MethodInit()
        {
        }

        public void MethodStart()
        {
            if (!s_IsRequested || s_IsTourStarted)
            {
                return;
            }

            s_IsTourStarted = true;
            m_LifetimeCts = new CancellationTokenSource();
            RunTourAsync(m_LifetimeCts.Token).Forget();
        }

        private void OnDestroy()
        {
            m_LifetimeCts?.Cancel();
            m_LifetimeCts?.Dispose();
        }

        private async UniTaskVoid RunTourAsync(CancellationToken token)
        {
            var watch = Stopwatch.StartNew();

            try
            {
                if (!await WaitAsync(IsGameReady, LoadTimeoutSeconds, "старт игры", token))
                {
                    Finish();
                    return;
                }

                // Экран загрузки убирается, когда прогреются уже записанные шейдеры.
                await UniTask.Delay(TimeSpan.FromSeconds(1f), DelayType.Realtime, cancellationToken: token);

                if (!TryResolvePlayer())
                {
                    Finish();
                    return;
                }

                BeginTour();

                var locations = CollectTourLocations(m_LocationService.CurrentLocation.CurrentValue);
                Log($"начат обход: локаций {locations.Count}, запись шейдеров " +
                    (ShaderWarmupController.IsTracing ? "идёт" : "НЕ идёт (нет аргумента -traceShaders или это редактор)"));

                for (int i = 0; i < locations.Count; i++)
                {
                    if (await MoveToLocationAsync(locations[i], token))
                    {
                        await TourLocationAsync(locations[i], token);
                    }
                }

                EndTour();
                Log($"обход закончен за {watch.Elapsed.TotalMinutes:F1} мин: {string.Join("; ", m_Report)}. " +
                    SaveShaderTrace());
            }
            catch (OperationCanceledException)
            {
                // Ядро выгрузилось (выход в меню или возврат к сохранению) - обход прерван.
                Debug.LogWarning(LogPrefix + "обход прерван: ядро игры выгрузилось");
                return;
            }
            catch (Exception exception)
            {
                Debug.LogException(exception, this);
                Debug.LogError(LogPrefix + "обход прерван ошибкой", this);

                // Записанное до ошибки тоже пригодится - сохраняется до EndTour, чтобы ошибка там запись не потеряла.
                if (ShaderWarmupController.IsTracing)
                {
                    Log(SaveShaderTrace());
                }

                EndTour();
            }

            Finish();
        }

        private bool IsGameReady()
        {
            // Пока виден экран загрузки, игра стоит на паузе (Time.timeScale = 0) - плавление и разрастание не шли бы.
            var current = m_LocationService?.CurrentLocation.CurrentValue;
            return current != null && m_LocationService.IsLocationLoaded(current) && !m_LocationService.IsSceneOperationRunning
                   && !LocationGameStarter.IsLoading;
        }

        #region Игрок

        private bool TryResolvePlayer()
        {
            m_PlayerRoot = m_PlayerLocator?.PlayerTransform;

            if (m_PlayerRoot == null)
            {
                var player = GameObject.FindGameObjectWithTag(PlayerTag);
                m_PlayerRoot = player != null ? player.transform : null;
            }

            m_PlayerBody = m_PlayerRoot != null ? m_PlayerRoot.GetComponent<CharacterController>() : null;
            m_PlayerMovement = m_PlayerRoot != null ? m_PlayerRoot.GetComponent<PlayerMovementStateMachine>() : null;

            if (m_PlayerBody == null || m_PlayerMovement == null || m_PlayerMovement.CameraTransform == null)
            {
                Debug.LogError(LogPrefix + "не найден игрок (CharacterController, PlayerMovementStateMachine с камерой) - обход невозможен", this);
                return false;
            }

            m_CameraTransform = m_PlayerMovement.CameraTransform;
            m_PlayerCamera = m_PlayerRoot.GetComponentInChildren<CinemachineCamera>(true);
            m_Lantern = m_PlayerRoot.GetComponentInChildren<LanternActivationController>(true);

            m_StandHeight = m_PlayerMovement.GetStandingHeight();
            m_StandCameraLocalY = m_CameraTransform.localPosition.y;
            m_CrouchCameraLocalY = m_StandCameraLocalY - (m_StandHeight - m_PlayerMovement.GetCrouchHeight());
            m_EyeHeight = m_CameraTransform.position.y - m_PlayerRoot.position.y;
            m_MinFloorNormalY = Mathf.Cos(m_PlayerBody.slopeLimit * Mathf.Deg2Rad);

            // Полы и препятствия - то, с чем сталкивается игрок.
            int layer = m_PlayerRoot.gameObject.layer;
            m_PlayerCollisionMask = 0;

            for (int i = 0; i < 32; i++)
            {
                if (!Physics.GetIgnoreLayerCollision(layer, i))
                {
                    m_PlayerCollisionMask |= 1 << i;
                }
            }

            m_PlayerCollisionMask &= ~m_PlayerBody.excludeLayers.value;
            return true;
        }

        private void BeginTour()
        {
            if (m_MuteAudio)
            {
                m_AudioVolume = AudioListener.volume;
                AudioListener.volume = 0f;
            }

            // Сюжетные камеры (заставки) не перехватывают вид: камера игрока главнее всех.
            if (m_PlayerCamera != null)
            {
                m_CameraPriority = m_PlayerCamera.Priority;
                m_PlayerCamera.Priority = TourCameraPriority;
                m_PlayerCamera.Prioritize();
            }

            // Окно игры свернули или переключились на другое - обход идёт дальше.
            m_RunInBackground = Application.runInBackground;
            Application.runInBackground = true;
            UnlockFrameRate();
        }

        private void EndTour()
        {
            if (m_PlayerRoot == null)
            {
                return;
            }

            SetLanternMode(0);
            SetCameraLocalY(m_StandCameraLocalY);
            SetView(m_PlayerRoot.eulerAngles.y, 0f);

            if (m_PlayerCamera != null)
            {
                m_PlayerCamera.Priority = m_CameraPriority;
            }

            if (m_MuteAudio)
            {
                AudioListener.volume = m_AudioVolume;
            }

            Application.runInBackground = m_RunInBackground;
        }

        private void UnlockFrameRate()
        {
            if (m_UnlockFrameRate)
            {
                QualitySettings.vSyncCount = 0;
                Application.targetFrameRate = -1;
            }
        }

        private void Teleport(Vector3 floorPoint)
        {
            // CharacterController не даёт переставить игрока, пока включён.
            m_PlayerBody.enabled = false;
            m_PlayerRoot.position = floorPoint + Vector3.up * TeleportLift;
            m_PlayerBody.enabled = true;

            if (m_PlayerCamera != null)
            {
                m_PlayerCamera.PreviousStateIsValid = false;
            }
        }

        private void SetView(float yaw, float pitch)
        {
            // Поворот влево-вправо - у корня игрока, наклон - у камеры (как в PlayerCameraController).
            m_PlayerRoot.rotation = Quaternion.Euler(0f, yaw, 0f);
            m_CameraTransform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        }

        private void SetCameraLocalY(float localY)
        {
            var position = m_CameraTransform.localPosition;
            position.y = localY;
            m_CameraTransform.localPosition = position;
        }

        private void SetLanternMode(int mode)
        {
            if (m_Lantern == null)
            {
                return;
            }

            switch (mode)
            {
                case 1:
                    m_Lantern.ActivateLantern();
                    break;
                case 2:
                    m_Lantern.SetFastLantern(true);
                    break;
                default:
                    m_Lantern.DeactivateLantern();
                    break;
            }
        }

        private bool IsPlayerCollider(Collider target)
        {
            return target.transform == m_PlayerRoot || target.transform.IsChildOf(m_PlayerRoot);
        }

        #endregion

        #region Локации

        /// <summary>
        /// Локации каталога, до которых можно дойти переходами от стартовой, - в порядке удаления от неё.
        /// </summary>
        private List<LocationDefinitionSO> CollectTourLocations(LocationDefinitionSO start)
        {
            var catalog = m_LocationService.Catalog;
            var result = new List<LocationDefinitionSO> { start };

            for (int i = 0; i < result.Count; i++)
            {
                foreach (var transition in catalog.Transitions)
                {
                    if (!IsUsable(transition) || !transition.Connects(result[i]))
                    {
                        continue;
                    }

                    var next = transition.GetOpposite(result[i]);

                    if (!result.Contains(next))
                    {
                        result.Add(next);
                    }
                }
            }

            foreach (var location in catalog.Locations)
            {
                if (location == null || result.Contains(location))
                {
                    continue;
                }

                Debug.LogWarning(LogPrefix + (IsInBuild(location)
                    ? $"локация {location.name} не связана переходами со стартовой - пропущена"
                    : $"сцены локации {location.name} нет в Build Settings - пропущена"), this);
            }

            return result;
        }

        private static bool IsInBuild(LocationDefinitionSO location)
        {
            return location != null && SceneUtility.GetBuildIndexByScenePath(location.ScenePath) >= 0;
        }

        private static bool IsUsable(LocationTransitionDefinitionSO transition)
        {
            return transition != null && IsInBuild(transition.LocationA) && IsInBuild(transition.LocationB);
        }

        /// <summary>
        /// Ведёт игру в локацию так же, как её прошёл бы игрок: через переходы, по триггерам на их концах.
        /// </summary>
        private async UniTask<bool> MoveToLocationAsync(LocationDefinitionSO target, CancellationToken token)
        {
            var current = m_LocationService.CurrentLocation.CurrentValue;

            if (current == target)
            {
                return true;
            }

            if (!TryFindPath(current, target))
            {
                Debug.LogWarning(LogPrefix + $"нет пути переходами из {current.name} в {target.name} - локация пропущена", this);
                return false;
            }

            var path = new List<(LocationTransitionDefinitionSO transition, LocationDefinitionSO location)>(m_Path);

            foreach (var (transition, location) in path)
            {
                var from = m_LocationService.CurrentLocation.CurrentValue;
                Log($"переход {from.name} -> {location.name} ({transition.name})");

                // Игрок вошёл в переход: соседняя локация грузится.
                m_LocationService.PlayerTouchedGate(transition, from);

                if (!await WaitAsync(() => m_LocationService.IsLocationLoaded(location) && !m_LocationService.IsSceneOperationRunning,
                        LoadTimeoutSeconds, $"загрузка {location.name}", token))
                {
                    return false;
                }

                await PrepareLoadedScenesAsync(token);

                // Пока игрок переходит, включены все этажи: первая точка обзора может оказаться на этаже, который ещё
                // выключен (локация включает этажи у входа), - игрок провалился бы.
                await SetAllFloorsActiveAsync(m_FloorServices, true, token);

                // Игрок на другом конце: переносим его в новую локацию, пока прежняя ещё под ногами не выгрузилась.
                if (m_Viewpoints.TryGetValue(location.ScenePath, out var points) && points.Count > 0)
                {
                    Teleport(points[0]);
                }
                else
                {
                    Debug.LogWarning(LogPrefix + $"в локации {location.name} нет точек обзора - игрок не перенесён", this);
                }

                await UniTask.DelayFrame(2, cancellationToken: token);
                m_LocationService.PlayerTouchedGate(transition, location);

                if (!await WaitAsync(() => m_LocationService.CurrentLocation.CurrentValue == location && !m_LocationService.IsSceneOperationRunning,
                        LoadTimeoutSeconds, $"переход в {location.name}", token))
                {
                    return false;
                }

                ForgetUnloadedScenes();
                await SetAllFloorsActiveAsync(m_FloorServices, false, token);
            }

            return true;
        }

        private bool TryFindPath(LocationDefinitionSO from, LocationDefinitionSO to)
        {
            m_Path.Clear();
            var cameFrom = new Dictionary<LocationDefinitionSO, (LocationTransitionDefinitionSO transition, LocationDefinitionSO location)>();
            var queue = new Queue<LocationDefinitionSO>();
            queue.Enqueue(from);
            cameFrom[from] = (null, null);

            while (queue.Count > 0)
            {
                var location = queue.Dequeue();

                if (location == to)
                {
                    for (var step = to; step != from; step = cameFrom[step].location)
                    {
                        m_Path.Insert(0, (cameFrom[step].transition, step));
                    }

                    return true;
                }

                foreach (var transition in m_LocationService.Catalog.Transitions)
                {
                    if (!IsUsable(transition) || !transition.Connects(location))
                    {
                        continue;
                    }

                    var next = transition.GetOpposite(location);

                    if (!cameFrom.ContainsKey(next))
                    {
                        cameFrom[next] = (transition, location);
                        queue.Enqueue(next);
                    }
                }
            }

            return false;
        }

        /// <summary>
        /// Загруженные сцены локаций и переходов: боты выключаются, для новых сцен ставятся точки обзора - на всех этажах:
        /// этажи, которые включаются по мере движения игрока, на это время включены все.
        /// </summary>
        private async UniTask PrepareLoadedScenesAsync(CancellationToken token)
        {
            var catalog = m_LocationService.Catalog;
            var scenes = new List<Scene>();

            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var scene = SceneManager.GetSceneAt(i);

                if (scene.isLoaded && (catalog.FindLocationByScenePath(scene.path) != null || catalog.FindTransitionByScenePath(scene.path) != null))
                {
                    scenes.Add(scene);
                }
            }

            foreach (var scene in scenes)
            {
                if (!scene.isLoaded)
                {
                    continue;
                }

                DisableNpcs(scene);

                if (m_Viewpoints.ContainsKey(scene.path))
                {
                    continue;
                }

                CollectFloorServices(scene);
                await SetAllFloorsActiveAsync(m_SceneFloorServices, true, token);

                var watch = Stopwatch.StartNew();
                var points = new List<Vector3>();
                float spacing = CollectViewpoints(scene, points);
                m_Viewpoints.Add(scene.path, points);
                Log($"{scene.name}: точек обзора {points.Count} (сетка {spacing:F1} м, расчёт {watch.Elapsed.TotalMilliseconds:F0} мс)");

                await SetAllFloorsActiveAsync(m_SceneFloorServices, false, token);
            }

            // FPSController локации мог снова поставить 60 кадров.
            UnlockFrameRate();
        }

        private void DisableNpcs(Scene scene)
        {
            int count = 0;

            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var npc in root.GetComponentsInChildren<NpcController>(true))
                {
                    if (npc.enabled)
                    {
                        npc.enabled = false;
                        count++;
                    }
                }
            }

            if (count > 0)
            {
                Log($"{scene.name}: выключено ботов {count} (на время обхода никого не ловят)");
            }
        }

        /// <summary>
        /// Этажи сцены, которые включаются по мере движения игрока (в m_SceneFloorServices), - запоминаются и для общего ожидания.
        /// </summary>
        private void CollectFloorServices(Scene scene)
        {
            m_SceneFloorServices.Clear();

            foreach (var root in scene.GetRootGameObjects())
            {
                m_SceneFloorServices.AddRange(root.GetComponentsInChildren<ILocationFloorsService>(true));
            }

            foreach (var floors in m_SceneFloorServices)
            {
                if (!m_FloorServices.Contains(floors))
                {
                    m_FloorServices.Add(floors);
                }
            }
        }

        /// <summary>
        /// Включить все этажи (или снова только этажи рядом с игроком) и дождаться, пока они переключатся.
        /// </summary>
        private async UniTask SetAllFloorsActiveAsync(List<ILocationFloorsService> floorServices, bool isAllActive, CancellationToken token)
        {
            if (floorServices.Count == 0)
            {
                return;
            }

            foreach (var floors in floorServices)
            {
                if (IsAlive(floors))
                {
                    floors.SetAllFloorsActive(isAllActive);
                }
            }

            await WaitFloorsSettledAsync(token);
        }

        /// <summary>
        /// Ждёт, пока этажи вокруг игрока включатся целиком. Что игрок переместился, контроллер этажей замечает в своём
        /// следующем обновлении - поэтому сначала пропускаются кадры.
        /// </summary>
        private async UniTask WaitFloorsSettledAsync(CancellationToken token)
        {
            if (m_FloorServices.Count == 0)
            {
                return;
            }

            await UniTask.DelayFrame(2, cancellationToken: token);
            await WaitAsync(AreFloorsSettled, LoadTimeoutSeconds, "включение этажей", token);
        }

        private bool AreFloorsSettled()
        {
            foreach (var floors in m_FloorServices)
            {
                if (IsAlive(floors) && !floors.IsSettled)
                {
                    return false;
                }
            }

            return true;
        }

        private static bool IsAlive(ILocationFloorsService floors)
        {
            return floors is UnityEngine.Object unityObject ? unityObject != null : floors != null;
        }

        private void ForgetUnloadedScenes()
        {
            var unloaded = new List<string>();

            foreach (var scenePath in m_Viewpoints.Keys)
            {
                if (!SceneManager.GetSceneByPath(scenePath).isLoaded)
                {
                    unloaded.Add(scenePath);
                }
            }

            foreach (var scenePath in unloaded)
            {
                m_Viewpoints.Remove(scenePath);
            }

            m_FloorServices.RemoveAll(floors => !IsAlive(floors));
        }

        private async UniTask TourLocationAsync(LocationDefinitionSO location, CancellationToken token)
        {
            var watch = Stopwatch.StartNew();
            await PrepareLoadedScenesAsync(token);

            // Сцена локации и её переходы (переход, пройденный с соседней локацией, второй раз не обходится).
            m_TourScenes.Clear();
            AddTourScene(location.ScenePath);

            foreach (var transition in m_LocationService.Catalog.Transitions)
            {
                if (transition != null && transition.Connects(location))
                {
                    AddTourScene(transition.ScenePath);
                }
            }

            int viewpointCount = 0;

            foreach (var scenePath in m_TourScenes)
            {
                var points = m_Viewpoints[scenePath];
                string sceneName = Path.GetFileNameWithoutExtension(scenePath);
                Log($"{sceneName}: обход {points.Count} точек обзора");
                await TourViewpointsAsync(sceneName, points, token);
                m_TouredScenes.Add(scenePath);
                viewpointCount += points.Count;
            }

            int looksBefore = m_RangeLookCount;
            int meltsBefore = m_MeltCount;
            int growsBefore = m_GrowCount;
            await TourInfectionAsync(token);

            string report = $"{location.name}: точек обзора {viewpointCount}, осмотрено появившихся объектов " +
                            $"{m_RangeLookCount - looksBefore}, плавлений {m_MeltCount - meltsBefore}, " +
                            $"разрастаний {m_GrowCount - growsBefore}, {watch.Elapsed.TotalSeconds:F0} с";
            m_Report.Add(report);
            Log("пройдена локация " + report + (ShaderWarmupController.IsTracing
                ? $", записано состояний шейдеров: {ShaderWarmupController.TracedStateCount} " +
                  $"(вариантов {ShaderWarmupController.TracedVariantCount})"
                : ""));
        }

        private void AddTourScene(string scenePath)
        {
            if (!string.IsNullOrEmpty(scenePath) && m_Viewpoints.ContainsKey(scenePath)
                && !m_TouredScenes.Contains(scenePath) && !m_TourScenes.Contains(scenePath))
            {
                m_TourScenes.Add(scenePath);
            }
        }

        #endregion

        #region Точки обзора

        /// <summary>
        /// Сетка над всей сценой: в каждом столбце лучом сверху вниз находятся все полы, на которых помещается игрок.
        /// Возвращает шаг сетки.
        /// </summary>
        private float CollectViewpoints(Scene scene, List<Vector3> result)
        {
            if (!TryGetSceneBounds(scene, out var bounds))
            {
                return m_GridSpacing;
            }

            float spacing = m_GridSpacing;

            while (Mathf.CeilToInt(bounds.size.x / spacing) * Mathf.CeilToInt(bounds.size.z / spacing) > m_MaxColumnsPerScene)
            {
                spacing *= 1.25f;
            }

            float top = bounds.max.y + 1f;
            float bottom = bounds.min.y - 1f;

            for (float x = bounds.min.x + spacing * 0.5f; x <= bounds.max.x; x += spacing)
            {
                for (float z = bounds.min.z + spacing * 0.5f; z <= bounds.max.z; z += spacing)
                {
                    CollectFloors(new Vector3(x, top, z), bottom, result);
                }
            }

            // Этаж за этажом.
            result.Sort((a, b) =>
            {
                int floor = Mathf.RoundToInt(a.y).CompareTo(Mathf.RoundToInt(b.y));

                if (floor != 0)
                {
                    return floor;
                }

                int row = a.x.CompareTo(b.x);
                return row != 0 ? row : a.z.CompareTo(b.z);
            });

            return spacing;
        }

        private void CollectFloors(Vector3 origin, float bottom, List<Vector3> result)
        {
            for (int i = 0; i < MaxFloorsPerColumn && origin.y > bottom; i++)
            {
                if (!Physics.Raycast(origin, Vector3.down, out var hit, origin.y - bottom, m_PlayerCollisionMask, QueryTriggerInteraction.Ignore))
                {
                    return;
                }

                if (hit.normal.y >= m_MinFloorNormalY && !IsPlayerCollider(hit.collider) && IsStandable(hit.point))
                {
                    result.Add(hit.point);
                }

                // Дальше - из-под этой поверхности: изнутри и с обратной стороны коллайдеры лучом не задеваются.
                origin.y = hit.point.y - FloorStepDown;
            }
        }

        private bool IsStandable(Vector3 floorPoint)
        {
            float radius = m_PlayerBody.radius;
            Vector3 bottom = floorPoint + Vector3.up * (radius + StandClearance);
            Vector3 top = floorPoint + Vector3.up * Mathf.Max(radius + StandClearance, m_StandHeight - radius);

            int count = Physics.OverlapCapsuleNonAlloc(bottom, top, radius, m_Overlaps, m_PlayerCollisionMask, QueryTriggerInteraction.Ignore);

            for (int i = 0; i < count; i++)
            {
                if (!IsPlayerCollider(m_Overlaps[i]))
                {
                    return false;
                }
            }

            count = Physics.OverlapCapsuleNonAlloc(floorPoint + Vector3.up * radius, top, radius, m_Overlaps, Physics.AllLayers, QueryTriggerInteraction.Collide);

            for (int i = 0; i < count; i++)
            {
                var trigger = m_Overlaps[i];

                if (!trigger.isTrigger)
                {
                    continue;
                }

                // Триггер перехода сменил бы локацию, сюжетный - запустил бы сюжет.
                if (trigger.GetComponentInParent<LocationTransitionGate>() != null
                    || (m_SkipStoryTriggers && trigger.GetComponentInParent<StoryTriggerZone>() != null))
                {
                    return false;
                }
            }

            return true;
        }

        private static bool TryGetSceneBounds(Scene scene, out Bounds bounds)
        {
            bounds = default;
            bool hasBounds = false;

            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var target in root.GetComponentsInChildren<Renderer>())
                {
                    if (!target.enabled || target is ParticleSystemRenderer || target.bounds.size == Vector3.zero)
                    {
                        continue;
                    }

                    if (hasBounds)
                    {
                        bounds.Encapsulate(target.bounds);
                    }
                    else
                    {
                        bounds = target.bounds;
                        hasBounds = true;
                    }
                }
            }

            return hasBounds;
        }

        private async UniTask TourViewpointsAsync(string sceneName, List<Vector3> points, CancellationToken token)
        {
            for (int i = 0; i < points.Count; i++)
            {
                Teleport(points[i]);
                SetLanternMode(m_CycleLantern ? i % 3 : 0);
                await WaitFloorsSettledAsync(token);

                foreach (float yaw in s_Yaws)
                {
                    SetView(yaw, 0f);
                    await UniTask.DelayFrame(m_FramesPerView, cancellationToken: token);
                }

                SetView(0f, -m_LookUpPitch);
                await UniTask.DelayFrame(m_FramesPerView, cancellationToken: token);
                SetView(0f, m_LookDownPitch);
                await UniTask.DelayFrame(m_FramesPerView, cancellationToken: token);

                if (m_CrouchEvery > 0 && i % m_CrouchEvery == 0)
                {
                    SetCameraLocalY(m_CrouchCameraLocalY);

                    foreach (float yaw in s_Yaws)
                    {
                        SetView(yaw, 0f);
                        await UniTask.DelayFrame(m_FramesPerView, cancellationToken: token);
                    }

                    SetCameraLocalY(m_StandCameraLocalY);
                }

                if ((i + 1) % m_ProgressEvery == 0 || i == points.Count - 1)
                {
                    Log($"{sceneName}: точка {i + 1}/{points.Count}");
                }
            }

            SetLanternMode(0);
        }

        #endregion

        #region Заражение

        private async UniTask TourInfectionAsync(CancellationToken token)
        {
            CollectInfection();

            if (m_Zones.Count == 0 && m_MeltViews.Count == 0 && m_GrowViews.Count == 0)
            {
                return;
            }

            var bands = new List<Vector2>();

            foreach (var rangeObject in m_RangeObjects)
            {
                var band = new Vector2(rangeObject.MinInfectionPercent, rangeObject.MaxInfectionPercent);

                if (!bands.Contains(band))
                {
                    bands.Add(band);
                }
            }

            bands.Sort((a, b) => a.x.CompareTo(b.x));
            Log($"заражение: зон {m_Zones.Count}, диапазонов {bands.Count}, плавящихся объектов {m_MeltViews.Count}, гнёзд {m_GrowViews.Count}");

            // Объекты заражения стоят на разных этажах, а игрока переносит от одного к другому - включены все этажи.
            await SetAllFloorsActiveAsync(m_FloorServices, true, token);

            var startLevels = new List<float>();

            foreach (var zone in m_Zones)
            {
                startLevels.Add(zone.InfectionLevel.CurrentValue);
            }

            // Каждый диапазон: объекты появляются, на каждый смотрим, затем каждый плавится на глазах.
            foreach (var band in bands)
            {
                SetZonesLevel((band.x + band.y) * 0.5f);
                Log($"заражение {(band.x + band.y) * 0.5f:0.#}% - диапазон {band.x:0.#}-{band.y:0.#}%");
                await UniTask.DelayFrame(2, cancellationToken: token);

                foreach (var rangeObject in m_RangeObjects)
                {
                    if (rangeObject.MinInfectionPercent != band.x || rangeObject.MaxInfectionPercent != band.y)
                    {
                        continue;
                    }

                    foreach (var target in rangeObject.TargetObjects)
                    {
                        if (target == null || !target.activeInHierarchy)
                        {
                            continue;
                        }

                        if (target.TryGetComponent(out InfectionCleanupMeltView meltView))
                        {
                            await MeltOnCameraAsync(meltView, token);
                        }
                        else
                        {
                            await LookAtAsync(target, token);
                        }
                    }
                }

                await WaitAnimationsAsync(token);
            }

            // Максимум: открыты все аномалии зон - каждая плавится на глазах, каждое гнездо разрастается.
            if (m_Zones.Count > 0)
            {
                SetZonesLevel(100f);
                Log("заражение 100% - все аномалии");
                await UniTask.DelayFrame(2, cancellationToken: token);
            }

            foreach (var meltView in m_MeltViews)
            {
                await MeltOnCameraAsync(meltView, token);
            }

            foreach (var growView in m_GrowViews)
            {
                await GrowOnCameraAsync(growView, token);
            }

            await WaitAnimationsAsync(token);

            for (int i = 0; i < m_Zones.Count; i++)
            {
                m_Zones[i].SetInfection(startLevels[i]);
            }

            await UniTask.DelayFrame(2, cancellationToken: token);
            await WaitAnimationsAsync(token);
            await SetAllFloorsActiveAsync(m_FloorServices, false, token);
        }

        private void CollectInfection()
        {
            m_Zones.Clear();
            m_RangeObjects.Clear();
            m_MeltViews.Clear();
            m_GrowViews.Clear();

            foreach (var scenePath in m_TourScenes)
            {
                var scene = SceneManager.GetSceneByPath(scenePath);

                if (!scene.isLoaded)
                {
                    continue;
                }

                foreach (var root in scene.GetRootGameObjects())
                {
                    m_Zones.AddRange(root.GetComponentsInChildren<IInfectionZone>(true));
                    m_RangeObjects.AddRange(root.GetComponentsInChildren<InfectionRangeObject>(true));
                    m_MeltViews.AddRange(root.GetComponentsInChildren<InfectionCleanupMeltView>(true));
                    m_GrowViews.AddRange(root.GetComponentsInChildren<InfectionSpreadGrowView>(true));
                }
            }
        }

        private void SetZonesLevel(float level)
        {
            foreach (var zone in m_Zones)
            {
                zone.SetInfection(level);
            }
        }

        private async UniTask LookAtAsync(GameObject target, CancellationToken token)
        {
            if (!TryGetRendererBounds(target, out var bounds))
            {
                return;
            }

            AimAt(bounds, target.transform);
            m_RangeLookCount++;
            await UniTask.DelayFrame(m_FramesPerView, cancellationToken: token);
            await UniTask.Delay(TimeSpan.FromSeconds(m_LookAtSeconds), DelayType.Realtime, cancellationToken: token);
        }

        private async UniTask MeltOnCameraAsync(InfectionCleanupMeltView view, CancellationToken token)
        {
            if (view == null || !view.isActiveAndEnabled || view.IsPlaying || !TryGetRendererBounds(view.gameObject, out var bounds))
            {
                return;
            }

            // Сначала целый объект, потом - плавление.
            AimAt(bounds, view.transform);
            await UniTask.DelayFrame(m_FramesPerView, cancellationToken: token);
            view.Melt();
            m_MeltCount++;
            await WatchAsync(() => view != null && view.IsPlaying, token);
        }

        private async UniTask GrowOnCameraAsync(InfectionSpreadGrowView view, CancellationToken token)
        {
            if (view == null || !view.isActiveAndEnabled || view.IsPlaying || !TryGetRendererBounds(view.gameObject, out var bounds))
            {
                return;
            }

            AimAt(bounds, view.transform);
            await UniTask.DelayFrame(m_FramesPerView, cancellationToken: token);
            view.Grow();

            if (!view.IsPlaying)
            {
                return;
            }

            m_GrowCount++;
            await WatchAsync(() => view != null && view.IsPlaying, token);
        }

        private async UniTask WatchAsync(Func<bool> isPlaying, CancellationToken token)
        {
            if (m_WatchAnimationsToEnd)
            {
                await WaitAsync(() => !isPlaying(), AnimationTimeoutSeconds, "анимация заражения", token);
                // Пузыри и споры, выпущенные под конец, ещё летят.
                await UniTask.Delay(TimeSpan.FromSeconds(0.5f), DelayType.Realtime, cancellationToken: token);
                return;
            }

            await UniTask.Delay(TimeSpan.FromSeconds(m_LookAtSeconds), DelayType.Realtime, cancellationToken: token);
        }

        private async UniTask WaitAnimationsAsync(CancellationToken token)
        {
            await WaitAsync(() =>
            {
                foreach (var meltView in m_MeltViews)
                {
                    if (meltView != null && meltView.IsPlaying)
                    {
                        return false;
                    }
                }

                foreach (var growView in m_GrowViews)
                {
                    if (growView != null && growView.IsPlaying)
                    {
                        return false;
                    }
                }

                return true;
            }, AnimationTimeoutSeconds, "анимации заражения", token);
        }

        /// <summary>
        /// Ставит игрока на ближайшую точку обзора, откуда объект виден, и поворачивает камеру к нему.
        /// </summary>
        private void AimAt(Bounds bounds, Transform target)
        {
            Vector3 point = FindViewpointFor(bounds, target);
            Teleport(point);

            Vector3 direction = bounds.center - (point + Vector3.up * m_EyeHeight);
            float yaw = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
            float pitch = -Mathf.Atan2(direction.y, new Vector2(direction.x, direction.z).magnitude) * Mathf.Rad2Deg;
            SetView(yaw, Mathf.Clamp(pitch, -m_LookUpPitch, m_LookDownPitch));
        }

        private Vector3 FindViewpointFor(Bounds bounds, Transform target)
        {
            m_Candidates.Clear();
            float maxDistance = m_LookAtMaxDistance * m_LookAtMaxDistance;
            float nearestDistance = float.MaxValue;
            Vector3 nearest = m_PlayerRoot.position;

            foreach (var points in m_Viewpoints.Values)
            {
                foreach (var point in points)
                {
                    float distance = (point + Vector3.up * m_EyeHeight - bounds.center).sqrMagnitude;

                    if (distance < nearestDistance)
                    {
                        nearestDistance = distance;
                        nearest = point;
                    }

                    if (distance <= maxDistance)
                    {
                        m_Candidates.Add((distance, point));
                    }
                }
            }

            m_Candidates.Sort((a, b) => a.distance.CompareTo(b.distance));

            // Не изнутри объекта.
            var keepOut = bounds;
            keepOut.Expand(0.6f);
            int checks = 0;

            foreach (var (_, point) in m_Candidates)
            {
                Vector3 eye = point + Vector3.up * m_EyeHeight;

                if (keepOut.Contains(eye))
                {
                    continue;
                }

                if (HasLineOfSight(eye, bounds.center, target))
                {
                    return point;
                }

                if (++checks >= MaxLineOfSightChecks)
                {
                    break;
                }
            }

            return nearest;
        }

        private bool HasLineOfSight(Vector3 eye, Vector3 center, Transform target)
        {
            Vector3 direction = center - eye;
            float distance = direction.magnitude;

            if (distance < 0.01f)
            {
                return true;
            }

            int count = Physics.RaycastNonAlloc(eye, direction / distance, m_RayHits, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

            for (int i = 0; i < count; i++)
            {
                var hitTransform = m_RayHits[i].transform;

                if (hitTransform.IsChildOf(target) || IsPlayerCollider(m_RayHits[i].collider))
                {
                    continue;
                }

                if (m_RayHits[i].distance < distance - 0.3f)
                {
                    return false;
                }
            }

            return true;
        }

        private static bool TryGetRendererBounds(GameObject target, out Bounds bounds)
        {
            bounds = default;
            bool hasBounds = false;

            foreach (var targetRenderer in target.GetComponentsInChildren<Renderer>())
            {
                if (!targetRenderer.enabled || targetRenderer is ParticleSystemRenderer)
                {
                    continue;
                }

                if (hasBounds)
                {
                    bounds.Encapsulate(targetRenderer.bounds);
                }
                else
                {
                    bounds = targetRenderer.bounds;
                    hasBounds = true;
                }
            }

            return hasBounds;
        }

        #endregion

        private async UniTask<bool> WaitAsync(Func<bool> condition, float timeoutSeconds, string what, CancellationToken token)
        {
            float deadline = Time.realtimeSinceStartup + timeoutSeconds;

            while (!condition())
            {
                if (Time.realtimeSinceStartup > deadline)
                {
                    Debug.LogError(LogPrefix + $"не дождался: {what} (дольше {timeoutSeconds:F0} с)", this);
                    return false;
                }

                await UniTask.Yield(token);
            }

            return true;
        }

        /// <summary>
        /// Сохраняет запись шейдеров сразу, не дожидаясь выхода из игры, и возвращает итог для лога.
        /// </summary>
        private static string SaveShaderTrace()
        {
            if (!ShaderWarmupController.IsTracing)
            {
                return "Записи не было.";
            }

            if (ShaderWarmupController.SaveTrace())
            {
                return $"Запись сохранена: состояний шейдеров {ShaderWarmupController.TracedStateCount}, вариантов " +
                       $"{ShaderWarmupController.TracedVariantCount} (путь файла - в строке [ShaderWarmup] выше).";
            }

            return ShaderWarmupController.TracedStateCount == 0
                ? "Запись ПУСТАЯ (0 состояний шейдеров) - файл не сохранён, прежний файл не перезаписан."
                : "Запись НЕ сохранена - см. ошибку [ShaderWarmup] выше.";
        }

        private void Finish()
        {
            Log("выход из игры");

#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private static void DeleteTourSaves()
        {
            try
            {
                if (Directory.Exists(TourSavesFolder))
                {
                    Directory.Delete(TourSavesFolder, true);
                }
            }
            catch (Exception exception)
            {
                Debug.LogWarning(LogPrefix + $"не удалось удалить сохранения обхода {TourSavesFolder}: {exception.Message}");
            }
        }

        private static void Log(string message)
        {
            // Без стека вызовов: в Player.log каждая строка - одна строка.
            Debug.LogFormat(LogType.Log, LogOption.NoStacktrace, null, "{0}", LogPrefix + message);
        }
    }
}
