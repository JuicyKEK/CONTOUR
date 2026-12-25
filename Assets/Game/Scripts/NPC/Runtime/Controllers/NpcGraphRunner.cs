using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Game.Scripts.Contracts;
using GBS;
using GBS.Data;
using GBS.Runtime;
using GBS.Save;
using JuicyDI;
using UnityEngine;
using UnityEngine.AI;

namespace Game.Scripts.NPC.Runtime.Controllers
{
    /// <summary>
    /// Свой граф GBS у бота: поведение бота со сценой (сотрудник газовой службы с протоколом, мимик у будки)
    /// описывается отдельным графом, а не веткой основного сюжета. Граф идёт параллельно основному сюжету
    /// и видит то же состояние сюжета (флаги и сигналы: "ворота открыты", "документы проверены"...).
    ///
    /// Шаги графа для бота - в меню "NPC/..." (идти в точку, погоня, погоня, которая не сбрасывается, превращение,
    /// отдать запасы, исчезнуть; условия "дошёл", "ударил игрока", "игрок взаимодействовал"...). Они управляют именно этим
    /// ботом. "NPC/Set Relentless" (NpcController.SetRelentless) - настройка бота, а не шаг графа: держится, пока её не
    /// снимут (тем же шагом, "Потерять интерес", "Обход", "NPC/Despawn"), и в сейв не пишется - после загрузки её снова
    /// ставит нода, с которой граф начинается (у двухголового - «Погоня» и «Стучит в хозблок»).
    /// Точки и маршруты сцены граф называет ключами - их сопоставление объектам сцены задаётся здесь
    /// (в графе нельзя хранить ссылки на объекты сцены).
    ///
    /// Граф запускается с начала, когда бот появляется (объект включается). Если бот выключается посреди графа
    /// (этажи локации выключают части этажа вместе с ботами, бота выключили снаружи), граф встаёт на паузу и при
    /// следующем включении бота продолжается с той же ноды: её действия выполняются заново, условия переходов
    /// ждутся заново - сигналы, пришедшие, пока бот был выключен, для условий "после входа в ноду" не считаются.
    /// Граф, уже дошедший до End, при следующем включении бота запускается с начала, как и раньше (если отмечено
    /// m_RunOnEnable). Stop() и Run() сбрасывают граф полностью; шаг "NPC/Despawn" тоже завершает граф полностью -
    /// снова появившийся бот начнёт граф с начала.
    ///
    /// Сохранение игры - чекпоинт для бота (m_CheckpointStarts). Шаг графа и место бота в сейв не пишутся. Для чекпоинта
    /// игрока (ключ из каталога, как в действии графа "Save/Set Player Checkpoint"; сам чекпоинт может стоять в другой
    /// сцене) задаётся, где бот появится (точка в его сцене) и с какой ноды его графа начнёт. Когда бот впервые появляется
    /// после загрузки сохранения, сделанного на этом чекпоинте, он встаёт на точку (на ближайшее место NavMesh не дальше
    /// StartPointSearchRadius, поворот - как у точки; NavMesh рядом нет - стоит, где стоит в сцене) и начинает граф с этой
    /// ноды: её действия выполняются, условия ждутся. Только пока чекпоинт игрока тот же, с которого загрузились: бот,
    /// впервые появившийся уже после смены чекпоинта, начинает граф с начала. Для чекпоинта нет записи (или бот без ключа
    /// m_StateId) - после загрузки граф с начала, по флагам сюжета, как раньше.
    ///
    /// Сцену бота выгрузили и загрузили снова, без загрузки сохранения: граф продолжается с той же ноды, как после
    /// выключения бота, а бот появляется, где стоит в сцене (его точка появления), - не на месте, где был. Этот шаг
    /// помнит GBSStarter (IGBSRunnerProgressStore) до следующей загрузки игры, по ключу: путь сцены и ключ бота
    /// m_StateId (проставляется сам при сохранении сцены - NpcGraphRunnerIdBaker). Граф завершён (End, "NPC/Despawn",
    /// Stop(), Run()) - при следующем появлении с начала, как раньше.
    /// </summary>
    public class NpcGraphRunner : MonoBehaviour
    {
        [Serializable]
        public struct NamedPoint
        {
            [Tooltip("Ключ точки, по которому её называет граф (например 'Gate', 'BoothWindow', 'Exit').")]
            public string Key;
            public Transform Point;
        }

        [Serializable]
        public struct NamedRoute
        {
            [Tooltip("Ключ маршрута, по которому его называет граф.")]
            public string Key;
            public NpcPatrolRoute Route;
        }

        /// <summary>
        /// Счётчики событий бота на входе в текущую ноду графа: условия "NPC/..." ждут событий после входа в ноду.
        /// </summary>
        public struct Snapshot
        {
            public int Hits;
            public int Kills;
            public int Arrivals;
            public int Interactions;
            public int ActionSerial;
        }

        /// <summary>
        /// Старт бота после загрузки сохранения, сделанного на чекпоинте игрока: где бот появляется и с какой ноды
        /// начинает граф.
        /// </summary>
        [Serializable]
        public struct CheckpointStart
        {
            [Tooltip("Чекпоинт игрока - ключ из каталога, как в действии графа 'Save/Set Player Checkpoint'. Сам чекпоинт " +
                     "(LocationCheckpoint) может стоять в другой сцене.")]
            [StoryKey(StoryKeyKind.Checkpoint)] public string CheckpointId;
            [Tooltip("Где бот появляется - точка в его сцене; синяя стрелка (ось Z) - куда он смотрит. Пусто - бот стоит, " +
                     "где стоит в сцене.")]
            public Transform Point;
            [Tooltip("С какой ноды графа бота начинается граф (выбор из нод графа m_Graph).")]
            public string NodeId;
        }

        // Откуда начинается граф при запуске.
        private enum RunStart
        {
            // С начала (Start-нода).
            Beginning,
            // С шага, на котором бот исчез со сцены (сцену выгрузили) в этой игре.
            Remembered,
            // С ноды, заданной для чекпоинта, с которого загружена игра.
            Checkpoint
        }

        [SerializeField] private NpcController m_Npc;
        [SerializeField] private GBSGraphSO m_Graph;
        [Tooltip("Запускать граф (с начала), когда бот появляется - включается объект. Граф, прерванный выключением " +
                 "бота, при включении продолжается с той же ноды и без этой галочки.")]
        [SerializeField] private bool m_RunOnEnable = true;
        [SerializeField] private NamedPoint[] m_Points = Array.Empty<NamedPoint>();
        [SerializeField] private NamedRoute[] m_Routes = Array.Empty<NamedRoute>();
        [Tooltip("Сохранение как чекпоинт для бота: после загрузки сохранения, сделанного на этом чекпоинте игрока, бот " +
                 "появляется в точке и начинает граф с ноды. Для чекпоинтов, которых здесь нет, граф после загрузки - с начала.")]
        [SerializeField] private CheckpointStart[] m_CheckpointStarts = Array.Empty<CheckpointStart>();
        [Tooltip("Ключ бота в сцене: по нему граф продолжает шаг после возврата на выгруженную сцену и старт с чекпоинта " +
                 "срабатывает один раз. Проставляется сам при сохранении сцены - руками не менять. Пусто - ни того, ни другого.")]
        [SerializeField] private string m_StateId;
        [Tooltip("Писать в консоль, в какую ноду графа вошёл бот.")]
        [SerializeField] private bool m_DebugLog;

        // Точка старта с чекпоинта не на NavMesh (на ступеньке, у стены) - ближайшее место NavMesh не дальше (м).
        private const float StartPointSearchRadius = 2f;

        private CancellationTokenSource m_Cts;
        private GBSGraphRunner m_Runner;

        // Где GBSStarter помнит шаг графа до следующей загрузки, и ключ этого бота.
        private IGBSRunnerProgressStore m_ProgressStore;
        private string m_ProgressKey;
        // Запомненный шаг и старт с чекпоинта берутся только при первом запуске графа на сцене; Stop()/Run() - с начала.
        private bool m_CanRestoreProgress = true;

        public NpcController Npc => m_Npc;
        public GBSGraphSO Graph => m_Graph;
        public Snapshot NodeEnterSnapshot { get; private set; }
        public bool IsRunning => m_Runner != null && m_Runner.IsRunning;
        public bool IsCompleted => m_Runner != null && m_Runner.IsCompleted;

        /// <summary>Ключ, по которому GBSStarter помнит шаг графа бота (для отладки и проверок); null - у бота нет m_StateId.</summary>
        public string ProgressKey => m_ProgressKey;

        /// <summary>Граф прерван выключением бота и продолжится с текущей ноды, когда бот включится.</summary>
        public bool IsPaused => m_Runner != null && !m_Runner.IsCompleted && m_Cts == null;

        /// <summary>Имя текущей ноды графа (для отладки и проверок).</summary>
        public string CurrentNodeName
        {
            get
            {
                if (m_Runner == null || string.IsNullOrEmpty(m_Runner.CurrentNodeId) || m_Graph == null)
                {
                    return null;
                }

                return m_Graph.GetNode(m_Runner.CurrentNodeId)?.NodeName;
            }
        }

        public event Action<string> NodeEntered;

        private void Awake()
        {
            if (m_Npc == null)
            {
                m_Npc = GetComponentInParent<NpcController>();
            }

            m_ProgressKey = BuildProgressKey();
        }

        private void OnEnable()
        {
            // Граф прерван выключением бота посреди сцены - продолжаем его, а не начинаем заново.
            if (m_Runner != null && !m_Runner.IsCompleted)
            {
                Resume();
                return;
            }

            // Бот впервые появился на сцене: запомненный шаг или старт с чекпоинта сработают и без m_RunOnEnable.
            if (m_Runner == null && m_CanRestoreProgress && (m_RunOnEnable || HasStartToRestore()))
            {
                Begin();
                return;
            }

            if (m_RunOnEnable)
            {
                Run();
            }
        }

        private void OnDisable()
        {
            Pause();
        }

        private void OnDestroy()
        {
            // Бот удаляется (сцену выгружают): его шаг запоминается до следующего появления бота (до загрузки игры).
            ReleaseProgress(true);
        }

        /// <summary>Запустить граф с начала (UnityEvent/сюжет).</summary>
        public void Run()
        {
            Stop();
            Begin();
        }

        /// <summary>Остановить граф совсем: следующий запуск - с начала, запомненный шаг забывается.</summary>
        public void Stop()
        {
            CancelRun();
            ReleaseProgress(false);
            m_Runner = null;
            m_CanRestoreProgress = false;
        }

        public bool TryGetPoint(string key, out Transform point)
        {
            foreach (var entry in m_Points)
            {
                if (entry.Key == key && entry.Point != null)
                {
                    point = entry.Point;
                    return true;
                }
            }

            point = null;
            return false;
        }

        public bool TryGetRoute(string key, out NpcPatrolRoute route)
        {
            foreach (var entry in m_Routes)
            {
                if (entry.Key == key && entry.Route != null)
                {
                    route = entry.Route;
                    return true;
                }
            }

            route = null;
            return false;
        }

        private void Begin()
        {
            CancelRun();

            if (m_Graph == null || m_Npc == null)
            {
                Debug.LogWarning($"[NPC] {name}: у NpcGraphRunner не назначен граф или бот.", this);
                return;
            }

            m_Cts = new CancellationTokenSource();
            RunAsync(m_Cts.Token).Forget();
        }

        private async UniTaskVoid RunAsync(CancellationToken token)
        {
            try
            {
                // Бот запускается JuicyDI (MethodStart) - граф ждёт его, чтобы команды не уходили в пустоту.
                await UniTask.WaitUntil(() => m_Npc.IsInitialized, cancellationToken: token);

                var state = StorySignals.Current;

                if (state == null)
                {
                    Debug.LogWarning($"[NPC] {name}: в сцене нет GBSStarter - граф бота работает со своим пустым состоянием сюжета " +
                                     "(флаги и сигналы основного сюжета ему не видны).", this);
                }

                // Состояние и прогресс основного сюжета - через интерфейсы модуля GBS.
                var baseResolver = new GBSDependencyResolver();
                var context = new StoryContext(state ?? new StoryState(), new NpcGraphResolver(this, baseResolver));
                var runner = new GBSGraphRunner(m_Graph, context, baseResolver.Resolve<IGBSGraphProgressProvider>());
                var recorder = baseResolver.Resolve<IGBSGraphProgressRecorder>();
                // Исход графа бота попадает в общий прогресс: его видят другие графы и сейв.
                runner.Completed += completed => recorder?.RecordGraphCompleted(completed.Graph, completed.Outcome);
                runner.NodeEntered += OnNodeEntered;
                // При первом запуске на сцене граф продолжает запомненный шаг или начинает с ноды, заданной для чекпоинта.
                var start = TrackProgress(runner, baseResolver.Resolve<IGBSRunnerProgressStore>(), out var checkpointStart);
                m_Runner = runner;

                if (m_DebugLog)
                {
                    Debug.Log(start switch
                    {
                        RunStart.Remembered => $"[NPC] {m_Npc.name}: граф '{m_Graph.GraphName}' продолжается с шага, на котором бот " +
                                               $"исчез со сцены, нода '{CurrentNodeName}'; бот стоит, где стоит в сцене, {m_Npc.transform.position}.",
                        RunStart.Checkpoint => $"[NPC] {m_Npc.name}: граф '{m_Graph.GraphName}' начинается с ноды '{CurrentNodeName}' - " +
                                               $"старт для чекпоинта '{checkpointStart.CheckpointId}', с которого загружена игра.",
                        _ => $"[NPC] {m_Npc.name}: граф '{m_Graph.GraphName}' запущен."
                    }, this);
                }

                // Старт с чекпоинта: бот сначала встаёт на точку, потом нода выполняет свои действия.
                if (start == RunStart.Checkpoint)
                {
                    PlaceAtCheckpointStart(checkpointStart);
                }

                TakeSnapshot();
                await runner.RunAsync(token);

                if (m_DebugLog && runner.IsCompleted)
                {
                    Debug.Log($"[NPC] {m_Npc.name}: граф '{m_Graph.GraphName}' завершён.", this);
                }
            }
            catch (OperationCanceledException)
            {
                // Бот исчез или граф перезапущен.
            }
        }

        /// <summary>
        /// Бот выключился: отменяется только текущий проход графа, раннер с текущей нодой остаётся -
        /// при включении бота граф продолжится с неё.
        /// </summary>
        private void Pause()
        {
            CancelRun();

            if (m_DebugLog && m_Runner != null && !m_Runner.IsCompleted)
            {
                Debug.Log($"[NPC] {name}: бот выключен - граф '{m_Graph.GraphName}' на паузе, нода '{CurrentNodeName ?? "Start"}'.", this);
            }
        }

        private void Resume()
        {
            CancelRun();
            m_Cts = new CancellationTokenSource();
            ResumeAsync(m_Runner, m_Cts.Token).Forget();
        }

        private void CancelRun()
        {
            if (m_Cts == null)
            {
                return;
            }

            m_Cts.Cancel();
            m_Cts.Dispose();
            m_Cts = null;
        }

        /// <summary>
        /// Регистрирует граф у GBSStarter (IGBSRunnerProgressStore). При первом запуске на сцене ставит раннеру
        /// запомненный шаг (бот исчезал со сцены в этой игре) или, если граф в этой игре ещё не запускался, ноду, заданную
        /// для чекпоинта, с которого загружена игра. Возвращает, откуда начнётся граф.
        /// </summary>
        private RunStart TrackProgress(GBSGraphRunner runner, IGBSRunnerProgressStore store, out CheckpointStart checkpointStart)
        {
            checkpointStart = default;
            bool canRestore = m_CanRestoreProgress;
            m_CanRestoreProgress = false;

            if (store == null)
            {
                return RunStart.Beginning;
            }

            if (m_ProgressKey == null)
            {
                Debug.LogWarning($"[NPC] {name}: у NpcGraphRunner нет ключа m_StateId - граф не продолжит шаг после возврата на " +
                                 $"выгруженную сцену, старт с чекпоинта не сработает. Сохраните сцену '{gameObject.scene.name}', " +
                                 "ключ проставится сам.", this);
                return RunStart.Beginning;
            }

            var start = RunStart.Beginning;
            m_ProgressStore = store;

            if (canRestore)
            {
                var remembered = store.GetRunnerProgress(m_ProgressKey);

                if (IsResumable(remembered))
                {
                    runner.RestoreProgress(remembered);
                    start = RunStart.Remembered;
                }
                else if (!store.IsRunnerStarted(m_ProgressKey) && TryFindCheckpointStart(true, out checkpointStart))
                {
                    runner.RestoreProgress(new GBSGraphProgressData
                    {
                        GraphId = m_Graph.GraphId,
                        GraphName = m_Graph.GraphName,
                        CurrentNodeId = checkpointStart.NodeId
                    });

                    start = RunStart.Checkpoint;
                }
            }

            store.TrackRunner(m_ProgressKey, runner);
            return start;
        }

        /// <summary>
        /// Старт для чекпоинта, с которого загружена игра, - пока чекпоинт игрока всё тот же. Нода не задана или её нет
        /// в графе - старта нет (с предупреждением, если logProblems).
        /// </summary>
        private bool TryFindCheckpointStart(bool logProblems, out CheckpointStart result)
        {
            result = default;

            if (m_CheckpointStarts.Length == 0 || m_Graph == null)
            {
                return false;
            }

            // Не [Inject]: спрашивают и из OnEnable, а у бота, включённого на старте сцены, он раньше инжекта.
            var checkpointService = BinController.GetContext()?.GetBean<IPlayerCheckpointService>();
            string checkpointId = checkpointService?.LoadedCheckpointId;

            if (string.IsNullOrEmpty(checkpointId) || checkpointId != checkpointService.CheckpointId)
            {
                return false;
            }

            foreach (var entry in m_CheckpointStarts)
            {
                if (entry.CheckpointId != checkpointId)
                {
                    continue;
                }

                if (m_Graph.GetNode(entry.NodeId) is GBSStoryNodeData)
                {
                    result = entry;
                    return true;
                }

                if (logProblems)
                {
                    Debug.LogWarning($"[NPC] {name}: для чекпоинта '{checkpointId}' не выбрана нода графа '{m_Graph.GraphName}' " +
                                     "(или её больше нет в графе) - граф начнётся с начала.", this);
                }

                return false;
            }

            return false;
        }

        /// <summary>
        /// Поставить бота на точку старта с чекпоинта: на ближайшее место NavMesh (не дальше StartPointSearchRadius),
        /// повернуть, как смотрит точка. Точки нет или NavMesh рядом нет - бот стоит, где стоит в сцене.
        /// </summary>
        private void PlaceAtCheckpointStart(CheckpointStart start)
        {
            if (start.Point == null)
            {
                if (m_DebugLog)
                {
                    Debug.Log($"[NPC] {m_Npc.name}: у старта с чекпоинта нет точки - бот стоит, где стоит в сцене, {m_Npc.transform.position}.", this);
                }

                return;
            }

            var point = start.Point.position;
            int areaMask = m_Npc.Agent != null ? m_Npc.Agent.areaMask : NavMesh.AllAreas;

            if (!NavMesh.SamplePosition(point, out var hit, StartPointSearchRadius, areaMask))
            {
                Debug.LogWarning($"[NPC] {m_Npc.name}: точка старта с чекпоинта '{start.Point.name}' {point} не на NavMesh (ближе " +
                                 $"{StartPointSearchRadius} м его нет) - бот стоит, где стоит в сцене, {m_Npc.transform.position}.", this);
                return;
            }

            float yaw = start.Point.eulerAngles.y;
            m_Npc.Teleport(hit.position, Quaternion.Euler(0f, yaw, 0f));

            if (m_DebugLog)
            {
                Debug.Log($"[NPC] {m_Npc.name}: встал на точку старта с чекпоинта '{start.Point.name}' {hit.position}, поворот {yaw:F0} " +
                          $"(до NavMesh {Vector3.Distance(point, hit.position):F2} м).", this);
            }
        }

        private void ReleaseProgress(bool keepProgress)
        {
            m_ProgressStore?.ReleaseRunner(m_ProgressKey, m_Runner, keepProgress);
            m_ProgressStore = null;
        }

        /// <summary>Есть запомненный шаг графа или старт с чекпоинта, который сработает при первом запуске.</summary>
        private bool HasStartToRestore()
        {
            // Не [Inject]: вызывается из OnEnable, а у бота, включённого на старте сцены, он раньше инжекта.
            var store = BinController.GetContext()?.GetBean<IGBSRunnerProgressStore>();

            if (store == null || m_ProgressKey == null)
            {
                return false;
            }

            return IsResumable(store.GetRunnerProgress(m_ProgressKey))
                   || (!store.IsRunnerStarted(m_ProgressKey) && TryFindCheckpointStart(false, out _));
        }

        private bool IsResumable(GBSGraphProgressData remembered)
        {
            return remembered != null && !remembered.IsCompleted && m_Graph != null && remembered.GraphId == m_Graph.GraphId
                   && m_Graph.GetNode(remembered.CurrentNodeId) != null;
        }

        private string BuildProgressKey()
        {
            // Как у объектов локации (LocationStateSaver.StateKey): путь сцены и ключ бота в сцене. Нет ключа - шаг не запоминается.
            return string.IsNullOrEmpty(m_StateId) ? null : $"{gameObject.scene.path}:{m_StateId}";
        }

        private async UniTaskVoid ResumeAsync(GBSGraphRunner runner, CancellationToken token)
        {
            try
            {
                // Прошлый проход отменён при выключении бота, но выходит из своих ожиданий только на ближайшем кадре.
                // Ждём его конца и ещё кадр: иначе условия ноды, которые ещё отменяются, не запустятся заново.
                await UniTask.WaitUntil(() => !runner.IsRunning, cancellationToken: token);
                await UniTask.NextFrame(token);

                if (m_DebugLog)
                {
                    Debug.Log($"[NPC] {m_Npc.name}: бот включён - граф '{m_Graph.GraphName}' продолжается, нода '{CurrentNodeName ?? "Start"}'.", this);
                }

                TakeSnapshot();

                // Раннер GBS сам продолжает с текущей ноды (как после загрузки сохранения): заново выполняет её действия.
                await runner.RunAsync(token);

                if (m_DebugLog && runner.IsCompleted)
                {
                    Debug.Log($"[NPC] {m_Npc.name}: граф '{m_Graph.GraphName}' завершён.", this);
                }
            }
            catch (OperationCanceledException)
            {
                // Бот снова выключился или граф остановлен.
            }
        }

        private void OnNodeEntered(GBSGraphRunner runner)
        {
            TakeSnapshot();
            string nodeName = CurrentNodeName;

            if (m_DebugLog)
            {
                Debug.Log($"[NPC] {m_Npc.name}: нода графа '{nodeName}'.", this);
            }

            NodeEntered?.Invoke(nodeName);
        }

        private void TakeSnapshot()
        {
            NodeEnterSnapshot = new Snapshot
            {
                Hits = m_Npc.HitCount,
                Kills = m_Npc.KillCount,
                Arrivals = m_Npc.ArrivedCount,
                Interactions = m_Npc.InteractedCount,
                ActionSerial = m_Npc.ActionSerial
            };
        }

        /// <summary>
        /// Шаги графа получают "своего" бота через context.Resolve&lt;NpcGraphRunner&gt;() / Resolve&lt;NpcController&gt;();
        /// всё остальное (подсказка, камера, фейдер...) - как в основном сюжете, из JuicyDI.
        /// </summary>
        private sealed class NpcGraphResolver : IStoryServiceResolver
        {
            private readonly NpcGraphRunner m_Owner;
            private readonly IStoryServiceResolver m_Base;

            public NpcGraphResolver(NpcGraphRunner owner, IStoryServiceResolver baseResolver)
            {
                m_Owner = owner;
                m_Base = baseResolver;
            }

            public T Resolve<T>() where T : class
            {
                if (m_Owner is T owner)
                {
                    return owner;
                }

                if (m_Owner.m_Npc is T npc)
                {
                    return npc;
                }

                return m_Base?.Resolve<T>();
            }

            public List<T> ResolveAll<T>() where T : class
            {
                return m_Base?.ResolveAll<T>() ?? new List<T>();
            }
        }
    }
}
