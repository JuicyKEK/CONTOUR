using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using GBS.Data;
using GBS.Runtime;
using GBS.Save;
using JuicyDI;
using JuicyDI.Attributes;
using UnityEngine;

namespace GBS
{
    /// <summary>
    /// Точка входа графов сюжета в сцене. Заменяет StoryManager:
    ///  - строит StoryContext (сервисы сцены он берёт из JuicyDI в момент обращения);
    ///  - запускает все графы из списка (граф со связанной Start-нодой сам
    ///    подождёт своё условие, например завершение другого графа);
    ///  - умеет сохранять/загружать прогресс во время игры.
    ///
    /// Зависимости сюжета НЕ инжектятся через [Inject]: контекст резолвит их сам и
    /// опционально (см. StoryContext, GBSStoryContextBuilder), поэтому сцена может работать вообще
    /// без ICameraDirector / ICutsceneDirector / IScreenFader и т.д.
    /// Для нестандартной сборки контекста повесьте рядом свой GBSStoryContextProvider
    /// или унаследуйтесь от GBSStarter и переопределите BuildContext().
    ///
    /// GBSStarter - владелец состояния сюжета (флаги и сигналы по ключам): отдаёт его сцене как
    /// IStoryState (StorySignalEmitter, StoryTriggerZone, NPC и т.д.) и сохраняет вместе с прогрессом.
    /// Шаг графов, которые запускает не он (графы NPC), он помнит по ключу запуска только до следующей загрузки
    /// (IGBSRunnerProgressStore) - в сейв этот шаг не пишется.
    ///
    /// Сохранение - только по вызову (IGBSProgressSave): проект подключает его к своей системе сохранений
    /// и вызывает на чекпоинтах. Загрузка - при старте сцены.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(200)]
    public class GBSStarter : MonoBehaviour, ISequence, IGBSGraphProgressProvider, IGBSGraphProgressRecorder, IGBSRunnerProgressStore,
        IStoryState, IGBSProgressSave
    {
        [Header("Graphs")]
        [SerializeField] private List<GBSGraphSO> m_Graphs = new List<GBSGraphSO>();

        [Header("Save")]
        [SerializeField] private bool m_LoadOnStart = true;

        [Header("Dependencies")]
        [Tooltip("Обычно пусто. Компонент-наследник GBSStoryContextProvider, если нужно полностью подменить " +
                 "сборку контекста сюжета (тесты, заглушки сервисов). Пусто - работает стандартная сборка ниже.")]
        [SerializeField] private GBSStoryContextProvider m_ContextProvider;

        [Tooltip("Стандартная сборка контекста. Сервисы (подсказка, камеры, ввод...) берутся из JuicyDI сами. " +
                 "Галочки - проверка на старте: отметьте те, без которых сцена не работает, - если их нет, " +
                 "будет ошибка в консоли. Остальные могут отсутствовать.")]
        [SerializeField] private GBSStoryContextBuilder m_ContextBuilder = new GBSStoryContextBuilder();

        private readonly List<GBSGraphRunner> m_Runners = new List<GBSGraphRunner>();

        // Прогресс и исходы всех известных графов (свои, с других сцен, графы NPC, из сейва).
        private readonly IGBSProgressDataController m_ProgressData = new GBSProgressDataController();

        // Графы, которые запускает не этот стартер (графы NPC), - только до следующей загрузки, в сейв не пишутся: идущие
        // (ключ запуска -> раннер), шаг тех, чей владелец исчез со сцены, и ключи всех, что уже запускались.
        private readonly Dictionary<string, GBSGraphRunner> m_TrackedRunners = new Dictionary<string, GBSGraphRunner>();
        private readonly Dictionary<string, GBSGraphProgressData> m_ReleasedRunners = new Dictionary<string, GBSGraphProgressData>();
        private readonly HashSet<string> m_StartedRunners = new HashSet<string>();

        // Создаётся сразу (а не в MethodInit), чтобы сцена могла писать в состояние в любой момент.
        private readonly StoryState m_State = new StoryState();

        private StoryContext m_Context;
        private CancellationTokenSource m_LifetimeCts;

        public StoryContext Context => m_Context;
        public StoryState State => m_State;
        public IReadOnlyList<GBSGraphRunner> Runners => m_Runners;

        public void MethodInit()
        {
            m_Context = BuildContext();

            CreateRunners();

            // Сейв грузим в MethodInit: он у всех участников идёт раньше любого MethodStart, поэтому
            // восстановление состояния не затрёт флаги, которые сцена выставит в своих MethodStart
            // (например DoorStoryFlagBridge - текущее состояние двери).
            if (m_LoadOnStart)
            {
                LoadProgress();
            }
        }

        /// <summary>
        /// Подменить провайдер контекста до инициализации (например, из тестов или бутстрапа).
        /// </summary>
        public void SetContextProvider(GBSStoryContextProvider provider)
        {
            m_ContextProvider = provider;
        }

        /// <summary>
        /// Сборка контекста. Порядок: явный провайдер -> провайдер на этом же объекте ->
        /// дефолтный билдер с опциональными зависимостями.
        /// Переопределяется в наследниках, если нужен полностью свой набор зависимостей.
        /// </summary>
        protected virtual StoryContext BuildContext()
        {
            var resolver = new GBSDependencyResolver();

            if (m_ContextProvider == null)
            {
                m_ContextProvider = GetComponent<GBSStoryContextProvider>();
            }

            if (m_ContextProvider != null)
            {
                return m_ContextProvider.CreateContext(resolver, m_State);
            }

            return m_ContextBuilder.Build(resolver, m_State);
        }

        public void MethodStart()
        {
            m_LifetimeCts = new CancellationTokenSource();

            for (int i = 0; i < m_Runners.Count; i++)
            {
                m_Runners[i].RunAsync(m_LifetimeCts.Token).Forget();
            }
        }

        public bool IsGraphCompleted(GBSGraphSO graph)
        {
            if (graph == null)
            {
                return false;
            }

            return m_ProgressData.IsCompleted(graph.GraphId);
        }

        public bool TryGetGraphOutcome(GBSGraphSO graph, out string outcome)
        {
            outcome = null;
            return graph != null && m_ProgressData.TryGetOutcome(graph.GraphId, out outcome);
        }

        public void RecordGraphCompleted(GBSGraphSO graph, string outcome)
        {
            if (graph != null)
            {
                m_ProgressData.RecordCompleted(graph.GraphId, graph.GraphName, outcome);
            }
        }

        public bool IsRunnerStarted(string runnerKey)
        {
            return !string.IsNullOrEmpty(runnerKey) && m_StartedRunners.Contains(runnerKey);
        }

        public GBSGraphProgressData GetRunnerProgress(string runnerKey)
        {
            return !string.IsNullOrEmpty(runnerKey) && m_ReleasedRunners.TryGetValue(runnerKey, out var progress) ? progress : null;
        }

        public void TrackRunner(string runnerKey, GBSGraphRunner runner)
        {
            if (string.IsNullOrEmpty(runnerKey) || runner == null)
            {
                return;
            }

            if (m_TrackedRunners.TryGetValue(runnerKey, out var tracked) && tracked != runner)
            {
                Debug.LogError($"[GBS] Два графа с одним ключом запуска '{runnerKey}' ('{tracked.Graph.GraphName}' и " +
                               $"'{runner.Graph.GraphName}') - шаг запоминается только у первого.", this);
                return;
            }

            m_TrackedRunners[runnerKey] = runner;
            m_StartedRunners.Add(runnerKey);
        }

        public void ReleaseRunner(string runnerKey, GBSGraphRunner runner, bool keepProgress)
        {
            if (string.IsNullOrEmpty(runnerKey))
            {
                return;
            }

            if (m_TrackedRunners.TryGetValue(runnerKey, out var tracked))
            {
                // Ключ занят другим графом (ошибка в TrackRunner) - его шаг не трогаем.
                if (tracked != runner)
                {
                    return;
                }

                m_TrackedRunners.Remove(runnerKey);
            }

            // Завершённый или ещё не вошедший ни в одну ноду граф не запоминается: следующий запуск - с начала.
            if (keepProgress && runner != null && !runner.IsCompleted && !string.IsNullOrEmpty(runner.CurrentNodeId))
            {
                m_ReleasedRunners[runnerKey] = runner.CaptureProgress();
            }
            else
            {
                m_ReleasedRunners.Remove(runnerKey);
            }
        }

        /// <summary>Сохранить прогресс сюжета в файл. false - не записано (причина в логе).</summary>
        public bool SaveProgress()
        {
            var data = new GBSSaveData();

            for (int i = 0; i < m_Runners.Count; i++)
            {
                m_ProgressData.Set(m_Runners[i].CaptureProgress());
            }

            // Свежий файл: графы других сцен и стартеров, которые этот стартер не запускал, не теряются.
            m_ProgressData.WriteTo(data, GBSSaveSystem.Load());

            foreach (var pair in m_State.Values)
            {
                data.StateKeys.Add(pair.Key);
                data.StateValues.Add(pair.Value);
            }

            return GBSSaveSystem.Save(data);
        }

        [ContextMenu("Save Progress")]
        private void SaveProgressFromContextMenu()
        {
            SaveProgress();
        }

        /// <summary>Загрузить прогресс. Вызывается автоматически на старте (m_LoadOnStart).</summary>
        [ContextMenu("Load Progress")]
        public void LoadProgress()
        {
            var data = GBSSaveSystem.Load();

            if (data == null)
            {
                return;
            }

            m_ProgressData.Load(data);

            for (int i = 0; i < m_Runners.Count; i++)
            {
                var runner = m_Runners[i];
                runner.RestoreProgress(m_ProgressData.Get(runner.Graph.GraphId));
            }

            m_State.Restore(data.GetStateValues());
        }

        /// <summary>Удалить файл сейва и сбросить прогресс в рантайме.</summary>
        [ContextMenu("Clear Progress")]
        public void ClearProgress()
        {
            GBSSaveSystem.Clear();

            m_ProgressData.Clear();
            m_State.Clear();

            // Графы NPC, что уже идут, продолжают идти; запомненный шаг исчезнувших и отметки о запуске - сбрасываются.
            m_ReleasedRunners.Clear();
            m_StartedRunners.Clear();

            for (int i = 0; i < m_Runners.Count; i++)
            {
                m_Runners[i].ResetProgress();
            }
        }

        private void OnDestroy()
        {
            m_LifetimeCts?.Cancel();
            m_LifetimeCts?.Dispose();
        }

        #region IStoryState - состояние сюжета для сцены

        public long Sequence => m_State.Sequence;

        public event Action<string> Changed
        {
            add => m_State.Changed += value;
            remove => m_State.Changed -= value;
        }

        public bool HasValue(string key) => m_State.HasValue(key);
        public int GetValue(string key) => m_State.GetValue(key);
        public bool GetFlag(string key) => m_State.GetFlag(key);
        public long GetLastChangeSequence(string key) => m_State.GetLastChangeSequence(key);
        public void SetValue(string key, int value) => m_State.SetValue(key, value);
        public void SetFlag(string key, bool value) => m_State.SetFlag(key, value);
        public void RaiseSignal(string key) => m_State.RaiseSignal(key);

        #endregion

        #region IGBSProgressSave - сохранение прогресса по вызову проекта

        bool IGBSProgressSave.HasSave => GBSSaveSystem.Exists();

        void IGBSProgressSave.DeleteSave() => GBSSaveSystem.Clear();

        #endregion

        private void CreateRunners()
        {
            m_Runners.Clear();

            for (int i = 0; i < m_Graphs.Count; i++)
            {
                var graph = m_Graphs[i];

                if (graph == null)
                {
                    continue;
                }

                var runner = new GBSGraphRunner(graph, m_Context, this);
                runner.Completed += OnGraphCompleted;
                m_Runners.Add(runner);
            }
        }

        private void OnGraphCompleted(GBSGraphRunner runner)
        {
            // Повторное прохождение графа перезаписывает исход.
            m_ProgressData.RecordCompleted(runner.Graph.GraphId, runner.Graph.GraphName, runner.Outcome);
        }
    }
}

