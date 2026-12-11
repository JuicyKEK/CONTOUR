using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using System.Threading;
using Cysharp.Threading.Tasks;
using Game.Scripts.LocationFloors.Runtime.Interfaces;
using Game.Scripts.LocationScene.Runtime.Controllers;
using Game.Scripts.LocationScene.Runtime.Data;
using Game.Scripts.LocationScene.Runtime.Interfaces;
using Game.Scripts.NPC.Runtime.Controllers;
using Game.Scripts.ShaderPrewarm.External.Controllers;
using JuicyDI;
using JuicyDI.Attributes;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Game.Scripts.LocationScene.External.Controllers
{
    /// <summary>
    /// Стартер сцены ядра игры - то же, что TestRoomStarter для сцены "всё в одном", но для игры из
    /// нескольких сцен: ядро (игрок, UI, контроллеры) + локации и переходы, которые грузятся аддитивно.
    ///
    /// Порядок старта:
    ///  1) выбирает локацию и чекпоинт: по сохранению игрока; если его нет - локацию, сцену которой
    ///     запустили саму по себе (Play в редакторе); иначе - стартовую локацию каталога;
    ///  2) грузит сцену локации и все её переходные сцены (а если игрок появится в переходной сцене - и
    ///     локацию на другом конце перехода);
    ///  3) инициализирует JuicyDI: сначала бины ядра, затем бины загруженных сцен;
    ///  4) ставит игрока на чекпоинт и включает его;
    ///  5) запускает одну общую последовательность MethodInit/MethodStart на ядро и стартовые сцены -
    ///     как в обычной сцене, поэтому механики восстанавливают сохранения и сюжет стартует, когда
    ///     локация уже на месте;
    ///  6) ждёт, пока мир будет готов к игре (см. ниже), снимает игру с паузы и убирает экран загрузки. Если игру
    ///     загружают после смерти игрока (IDeathReloadMark) или кнопкой "Загрузить игру" из главного меню
    ///     (LocationGameLauncher.IsWaitForContinue) - перед этим ждёт нажатия: значок загрузки стоит, на экране
    ///     "Нажмите для продолжения" (ILoadingContinue); пока ждём, ядро не обновляется - нажатие не доходит до механик.
    /// Дальше ядро каждый кадр обновляет только свои бины (CustomUpdate); бины сцены локации обновляет
    /// её LocationSceneStarter, а сцены, догруженные позже, целиком запускает LocationSceneController.
    ///
    /// Игрок выключен, пока локация не загрузилась, - иначе он падал бы в пустоту.
    ///
    /// Пока виден экран загрузки, игра стоит на паузе: Time.timeScale = 0 (не идут время игры, физика, таймеры
    /// сюжета, анимации) и AudioListener.pause (звук). Кадры при этом идут: сцены грузятся, бины обновляются
    /// (CustomUpdate), этажи включаются, значок загрузки крутится по реальному времени. Мир готов к игре, когда:
    ///  - загружены все нужные сцены локаций и переходов, и ни одна не грузится и не выгружается;
    ///  - этажи локаций переключились: нужные там, где стоит игрок, включены целиком (ILocationFloorsService.IsSettled);
    ///  - все включённые боты запустились (NpcController.IsInitialized), а их включённые агенты стоят на NavMesh
    ///    (выключенные боты - например, монстр, которого включит сюжет, - не ждутся);
    ///  - прогреты шейдеры и эффекты стартовых сцен показаны камере прогрева.
    /// Сцены, этажи и ботов экран загрузки ждёт не дольше World Ready Timeout Seconds (по реальному времени): потом в
    /// консоль - предупреждение, что именно не готово, и игра начинается как есть. Прогрев ждётся, как и раньше, до конца.
    /// </summary>
    [JDIMonoController]
    public class LocationGameStarter : MonoBehaviour
    {
        [Inject] private List<ISequence> m_StartSequence;
        [Inject] private List<IUpdateSequence> m_UpdateSequence;
        [Inject] private IDeathReloadMark m_DeathReloadMark;
        [Inject] private ILoadingContinue m_LoadingContinue;

        [Header("Ядро")]
        [SerializeField] private MainJDIController m_MainJDIController;
        [SerializeField] private LocationSceneController m_LocationSceneController;
        [SerializeField] private PlayerCheckpointController m_PlayerCheckpointController;

        [Header("Игрок")]
        [Tooltip("Корневой объект игрока в сцене ядра.")]
        [SerializeField] private GameObject m_Player;

        [Header("Загрузка")]
        [Tooltip("Объект экрана загрузки: включён, пока грузится локация. Можно не назначать.")]
        [SerializeField] private GameObject m_LoadingScreen;
        [Tooltip("Прогрев шейдеров за экраном загрузки (при первом старте за запуск игры). Можно не назначать.")]
        [SerializeField] private ShaderWarmupController m_ShaderWarmup;
        [Tooltip("Показ эффектов заражения стартовых сцен скрытой камере за экраном загрузки (ShaderPrewarmController). " +
                 "Можно не назначать.")]
        [SerializeField] private ShaderPrewarmController m_ShaderPrewarm;
        [Tooltip("Дольше этого (секунд реального времени) экран загрузки не ждёт готовности мира - сцен локаций, этажей и " +
                 "ботов: игра начинается как есть, в консоли - предупреждение, что не успело. Прогрев шейдеров ждётся до конца.")]
        [SerializeField, Min(1f)] private float m_WorldReadyTimeoutSeconds = 30f;
        [Tooltip("Писать в консоль, сколько экран загрузки ждал готовности мира.")]
        [SerializeField] private bool m_LogLoading = true;

        // Стартер, который сейчас держит экран загрузки и паузу (null - загрузки нет).
        private static LocationGameStarter s_LoadingStarter;

        private readonly List<LocationSceneStarter> m_SceneStarters = new();
        private readonly StringBuilder m_Builder = new(256);
        private readonly List<string> m_LoadingScenes = new();
        private readonly List<string> m_UnloadingScenes = new();

        private IGameUpdateSequenceController m_GameUpdateSequenceController;
        private CancellationTokenSource m_LifetimeCts;
        private List<ILocationFloorsService> m_FloorServices = new();
        private List<NpcController> m_Npcs = new();
        private float m_TimeScaleBeforeLoading = 1f;
        private float m_LoadingStartTime;
        private bool m_IsPaused;
        private bool m_IsWaitingForContinue;

        /// <summary>
        /// Идёт загрузка игры: виден экран загрузки, игра стоит на паузе (например, обход прогрева шейдеров ждёт, пока
        /// она закончится).
        /// </summary>
        public static bool IsLoading => s_LoadingStarter != null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            s_LoadingStarter = null;
        }

        private void Awake()
        {
            if (m_Player != null)
            {
                m_Player.SetActive(false);
            }

            s_LoadingStarter = this;
            SetLoadingScreenVisible(true);
            PauseGame();
        }

        private void Start()
        {
            m_LifetimeCts = new CancellationTokenSource();
            StartGameAsync(m_LifetimeCts.Token).Forget();
        }

        private void Update()
        {
            // Экран загрузки ждёт нажатия (после смерти, после "Загрузить игру"): ядро (в нём ввод игрока) не обновляется,
            // чтобы это нажатие не сработало в игре.
            if (m_IsWaitingForContinue)
            {
                return;
            }

            m_GameUpdateSequenceController?.UpdateSequence();
        }

        private void OnDestroy()
        {
            m_LifetimeCts?.Cancel();
            m_LifetimeCts?.Dispose();

            // Ядро выгрузилось, не дождавшись мира (выход в меню, возврат к сохранению) - паузу за собой не оставляем.
            ResumeTimeAndSound();

            if (s_LoadingStarter == this)
            {
                s_LoadingStarter = null;
            }
        }

        private async UniTaskVoid StartGameAsync(CancellationToken token)
        {
            // Прогрев идёт параллельно с загрузкой локации, а экран загрузки убирается, только когда он закончится:
            // иначе драйвер собирал бы шейдеры при первом показе объектов - фризами прямо в игре.
            var shaderWarmup = m_ShaderWarmup != null ? m_ShaderWarmup.WarmUpAsync(token) : UniTask.CompletedTask;

            ResolveStartPoint(out var location, out string checkpointId);

            if (location != null)
            {
                await m_LocationSceneController.LoadStartLocationAsync(location, checkpointId, token);
            }
            else
            {
                Debug.LogError("[LocationScene] Не с чего начать игру: в каталоге локаций не назначена стартовая локация.", this);
            }

            // Сначала ядро, потом сцены локаций: их бины зависят от сервисов ядра.
            m_MainJDIController.Init();

            m_LocationSceneController.CollectLoadedStarters(m_SceneStarters);

            for (int i = 0; i < m_SceneStarters.Count; i++)
            {
                m_SceneStarters[i].RegisterBeans();
            }

            // Игрок включается до общей последовательности: в своих MethodStart его уже ищут другие бины.
            SpawnPlayer(location, checkpointId);

            // После регистрации сцен локаций JuicyDI переинжектил списки - в них бины и ядра, и локаций.
            _ = new GameSequenceController(m_StartSequence);

            for (int i = 0; i < m_SceneStarters.Count; i++)
            {
                m_SceneStarters[i].StartUpdates();
            }

            m_GameUpdateSequenceController = new GameUpdateSequenceController(CollectCoreUpdateSequence());
            m_SceneStarters.Clear();

            m_LocationSceneController.CompleteStart();

            // Эффекты заражения стартовых сцен показываются скрытой камере тоже за экраном загрузки: иначе драйвер
            // собирал бы их шейдеры при первом плавлении или разрастании.
            var effectsPrewarm = m_ShaderPrewarm != null ? m_ShaderPrewarm.PrewarmStartAsync(token) : UniTask.CompletedTask;

            // Экран загрузки убирается и игра уходит с паузы, когда мир готов к игре и прогрев закончен.
            await UniTask.WhenAll(shaderWarmup, effectsPrewarm, WaitWorldReadyAsync(token));
            await WaitContinueAsync(token);
            FinishLoading();
        }

        /// <summary>
        /// Загрузка после смерти игрока (отметка IDeathReloadMark) или кнопкой "Загрузить игру" из главного меню (признак
        /// LocationGameLauncher.IsWaitForContinue): игра стоит на паузе с экраном загрузки, пока игрок не нажмёт любую
        /// клавишу или кнопку мыши и не отпустит всё (ILoadingContinue). Отметка и признак снимаются здесь - в конце этой
        /// загрузки. "Начать игру" из меню идёт без ожидания.
        /// </summary>
        private async UniTask WaitContinueAsync(CancellationToken token)
        {
            bool isDeathReload = m_DeathReloadMark != null && m_DeathReloadMark.IsDeathReload;

            if (!isDeathReload && !LocationGameLauncher.IsWaitForContinue)
            {
                return;
            }

            m_IsWaitingForContinue = true;

            try
            {
                if (m_LogLoading)
                {
                    Debug.Log($"[LocationScene] загрузка {(isDeathReload ? "после смерти" : "сохранения из меню")}: мир готов, " +
                              "ждём нажатия ('Нажмите для продолжения')", this);
                }

                if (m_LoadingContinue != null)
                {
                    await m_LoadingContinue.WaitForContinueAsync(token);
                }
            }
            finally
            {
                m_IsWaitingForContinue = false;

                if (m_DeathReloadMark != null)
                {
                    m_DeathReloadMark.SetDeathReload(false);
                }

                LocationGameLauncher.ResetWaitForContinue();
            }
        }

        /// <summary>
        /// Пока грузится мир, игра стоит на паузе: время игры (Time.timeScale) и звук (AudioListener.pause).
        /// </summary>
        private void PauseGame()
        {
            if (m_IsPaused)
            {
                return;
            }

            // Ядро перезапустили, пока игра стояла на паузе (например, во время осмотра предмета), - поставивший её
            // выгрузился вместе с прежним ядром и паузу уже не снимет, поэтому после загрузки время идёт как обычно.
            m_TimeScaleBeforeLoading = Time.timeScale > 0f ? Time.timeScale : 1f;
            m_LoadingStartTime = Time.realtimeSinceStartup;
            Time.timeScale = 0f;
            AudioListener.pause = true;
            m_IsPaused = true;
        }

        /// <summary>
        /// Мир готов - игра уходит с паузы и убирается экран загрузки: всё здесь и в этом порядке.
        /// </summary>
        private void FinishLoading()
        {
            ResumeTimeAndSound();
            SetLoadingScreenVisible(false);

            if (s_LoadingStarter == this)
            {
                s_LoadingStarter = null;
            }

            if (m_LogLoading)
            {
                Debug.Log($"[LocationScene] игра уходит с паузы (Time.timeScale = {Time.timeScale:F2}, звук включён), экран " +
                          $"загрузки убран: загрузка заняла {Time.realtimeSinceStartup - m_LoadingStartTime:F2} с", this);
            }
        }

        private void ResumeTimeAndSound()
        {
            if (!m_IsPaused)
            {
                return;
            }

            m_IsPaused = false;
            Time.timeScale = m_TimeScaleBeforeLoading;
            AudioListener.pause = false;
        }

        /// <summary>
        /// Ждёт, пока мир будет готов к игре (<see cref="IsWorldReady"/>), - каждый кадр, но не дольше
        /// World Ready Timeout Seconds по реальному времени: игра на паузе, её время стоит. Прогрев шейдеров и показ
        /// эффектов камере прогрева сюда не входят - их LocationGameStarter ждёт, как и раньше, до конца (у показа
        /// эффектов свой предел - Start Timeout Seconds в ShaderPrewarmController).
        /// </summary>
        private async UniTask WaitWorldReadyAsync(CancellationToken token)
        {
            // Боты и этажи - во всех стартовых сценах. Берутся из контейнера сейчас, а не через [Inject]: в сценах без
            // этажей или ботов пустой список давал бы предупреждения JuicyDI.
            var context = BinController.GetContext();
            m_FloorServices = context?.GetBeans<ILocationFloorsService>() ?? new List<ILocationFloorsService>();
            m_Npcs = context?.GetBeans<NpcController>() ?? new List<NpcController>();

            var watch = Stopwatch.StartNew();
            int frames = 0;

            // Хотя бы кадр: этажи и боты замечают поставленного на чекпоинт игрока в своём первом CustomUpdate.
            do
            {
                await UniTask.Yield(PlayerLoopTiming.Update, token);
                frames++;

                if (IsWorldReady(null))
                {
                    if (m_LogLoading)
                    {
                        Debug.Log($"[LocationScene] мир готов к игре (сцены, этажи, боты): после запуска сцен ждали " +
                                  $"{watch.Elapsed.TotalSeconds:F2} с, кадров {frames}; контроллеров этажей " +
                                  $"{m_FloorServices.Count}, ботов {m_Npcs.Count}", this);
                    }

                    return;
                }
            }
            while (watch.Elapsed.TotalSeconds < m_WorldReadyTimeoutSeconds);

            m_Builder.Clear();
            IsWorldReady(m_Builder);
            Debug.LogWarning($"[LocationScene] Мир не стал готов к игре за {m_WorldReadyTimeoutSeconds:F0} с (кадров {frames}) - " +
                             $"игра начинается как есть. Не готово:{m_Builder}", this);
        }

        /// <summary>
        /// Мир готов к игре: сцены загружены, этажи переключились, включённые боты запущены и стоят на NavMesh.
        /// <paramref name="notReady"/> не null - в него пишется всё, что не готово (иначе проверка останавливается на
        /// первом).
        /// </summary>
        private bool IsWorldReady(StringBuilder notReady)
        {
            bool isReady = true;

            if (!m_LocationSceneController.IsSceneSetReady)
            {
                isReady = false;

                if (notReady == null)
                {
                    return false;
                }

                m_LocationSceneController.GetSceneOperations(m_LoadingScenes, m_UnloadingScenes);
                notReady.Append("\n  сцены локаций: грузятся ").Append(m_LoadingScenes.Count > 0 ? string.Join(", ", m_LoadingScenes) : "-")
                    .Append("; выгружаются ").Append(m_UnloadingScenes.Count > 0 ? string.Join(", ", m_UnloadingScenes) : "-");
            }

            for (int i = 0; i < m_FloorServices.Count; i++)
            {
                var floors = m_FloorServices[i];

                if ((floors is UnityEngine.Object floorsObject && floorsObject == null) || floors.IsSettled)
                {
                    continue;
                }

                isReady = false;

                if (notReady == null)
                {
                    return false;
                }

                notReady.Append("\n  этажи '").Append(floors is Component component ? component.name : floors.GetType().Name)
                    .Append("': ещё включаются или выключаются");
            }

            for (int i = 0; i < m_Npcs.Count; i++)
            {
                var npc = m_Npcs[i];

                if (npc == null || !npc.isActiveAndEnabled || IsNpcReady(npc))
                {
                    continue;
                }

                isReady = false;

                if (notReady == null)
                {
                    return false;
                }

                notReady.Append("\n  бот '").Append(npc.name).Append("' (сцена ").Append(npc.gameObject.scene.name).Append("): ")
                    .Append(npc.IsInitialized ? "агент не стоит на NavMesh" : "не запущен (MethodStart)");
            }

            return isReady;
        }

        /// <summary>
        /// Бот запущен, и его агент, если включён, стоит на NavMesh (выключенный агент - бот стоит в позе, его не ждём).
        /// </summary>
        private static bool IsNpcReady(NpcController npc)
        {
            if (!npc.IsInitialized)
            {
                return false;
            }

            var agent = npc.Agent;
            return agent == null || !agent.isActiveAndEnabled || agent.isOnNavMesh;
        }

        private void ResolveStartPoint(out LocationDefinitionSO location, out string checkpointId)
        {
            var catalog = m_LocationSceneController.Catalog;

            if (catalog == null)
            {
                location = null;
                checkpointId = null;
                return;
            }

            // Сцена локации, которую запустили саму по себе (Play в редакторе), - ядро догрузилось к ней.
            var openedLocation = m_LocationSceneController.FindLoadedLocation();

            // Сохранение главнее открытой сцены: сюжет и остальные механики продолжат с сохранения,
            // значит и игрок должен стоять там, где сохранился.
            if (m_PlayerCheckpointController.TryReadSave(out var save))
            {
                location = catalog.FindLocation(save.LocationId);

                if (location != null)
                {
                    checkpointId = save.CheckpointId;

                    if (openedLocation != null && openedLocation != location)
                    {
                        Debug.Log($"[LocationScene] В сохранении игрока - локация '{location.name}': игра продолжается с неё, " +
                                  $"а открытая сцена локации '{openedLocation.name}' выгружается. Чтобы начать с открытой " +
                                  "сцены, удалите сохранения: UnityDev/Saves/Delete All Saves.", this);
                    }

                    return;
                }

                Debug.LogError($"[LocationScene] В сохранении игрока записана локация '{save.LocationId}', которой нет " +
                               $"в каталоге '{catalog.name}' - сохранённое местоположение игрока не используется.", this);
            }

            location = openedLocation != null ? openedLocation : catalog.StartLocation;
            checkpointId = location != null ? location.DefaultCheckpointId : null;
        }

        private void SpawnPlayer(LocationDefinitionSO location, string checkpointId)
        {
            if (m_Player == null)
            {
                Debug.LogError("[LocationScene] У LocationGameStarter не назначен объект игрока.", this);
                return;
            }

            if (location != null
                && m_PlayerCheckpointController.TryGetSpawnCheckpoint(location, checkpointId, out var checkpoint))
            {
                // Игрок выключен, поэтому его CharacterController не мешает телепортации.
                m_Player.transform.SetPositionAndRotation(checkpoint.Position, checkpoint.Rotation);
                m_PlayerCheckpointController.RestoreCheckpoint(location.LocationId, checkpoint.CheckpointId);
            }

            m_Player.SetActive(true);
        }

        /// <summary>
        /// Бины, которые обновляет ядро: все, кроме бинов стартовых сцен локаций, - тех обновляет стартер
        /// их сцены и перестаёт обновлять, когда сцена выгружается.
        /// </summary>
        private List<IUpdateSequence> CollectCoreUpdateSequence()
        {
            var result = new List<IUpdateSequence>();

            if (m_UpdateSequence == null)
            {
                return result;
            }

            var locationSceneHandles = new HashSet<int>();

            for (int i = 0; i < m_SceneStarters.Count; i++)
            {
                locationSceneHandles.Add(m_SceneStarters[i].gameObject.scene.handle);
            }

            for (int i = 0; i < m_UpdateSequence.Count; i++)
            {
                var bean = m_UpdateSequence[i];

                if (bean is Component component && locationSceneHandles.Contains(component.gameObject.scene.handle))
                {
                    continue;
                }

                result.Add(bean);
            }

            return result;
        }

        private void SetLoadingScreenVisible(bool isVisible)
        {
            if (m_LoadingScreen != null)
            {
                m_LoadingScreen.SetActive(isVisible);
            }
        }
    }
}
