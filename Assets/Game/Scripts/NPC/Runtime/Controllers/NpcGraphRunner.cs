using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using GBS;
using GBS.Data;
using GBS.Runtime;
using UnityEngine;

namespace Game.Scripts.NPC.Runtime.Controllers
{
    /// <summary>
    /// Свой граф GBS у бота: поведение бота со сценой (сотрудник газовой службы с протоколом, мимик у будки)
    /// описывается отдельным графом, а не веткой основного сюжета. Граф идёт параллельно основному сюжету
    /// и видит то же состояние сюжета (флаги и сигналы: "ворота открыты", "документы проверены"...).
    ///
    /// Шаги графа для бота - в меню "NPC/..." (идти в точку, погоня, превращение, отдать запасы, исчезнуть;
    /// условия "дошёл", "ударил игрока", "игрок взаимодействовал"...). Они управляют именно этим ботом.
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
    /// Прогресс графа бота не сохраняется: после загрузки сохранения сцена бота начинается сначала.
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

        [SerializeField] private NpcController m_Npc;
        [SerializeField] private GBSGraphSO m_Graph;
        [Tooltip("Запускать граф (с начала), когда бот появляется - включается объект. Граф, прерванный выключением " +
                 "бота, при включении продолжается с той же ноды и без этой галочки.")]
        [SerializeField] private bool m_RunOnEnable = true;
        [SerializeField] private NamedPoint[] m_Points = Array.Empty<NamedPoint>();
        [SerializeField] private NamedRoute[] m_Routes = Array.Empty<NamedRoute>();
        [Tooltip("Писать в консоль, в какую ноду графа вошёл бот.")]
        [SerializeField] private bool m_DebugLog;

        private CancellationTokenSource m_Cts;
        private GBSGraphRunner m_Runner;

        public NpcController Npc => m_Npc;
        public GBSGraphSO Graph => m_Graph;
        public Snapshot NodeEnterSnapshot { get; private set; }
        public bool IsRunning => m_Runner != null && m_Runner.IsRunning;
        public bool IsCompleted => m_Runner != null && m_Runner.IsCompleted;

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
        }

        private void OnEnable()
        {
            // Граф прерван выключением бота посреди сцены - продолжаем его, а не начинаем заново.
            if (m_Runner != null && !m_Runner.IsCompleted)
            {
                Resume();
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

        /// <summary>Запустить граф с начала (UnityEvent/сюжет).</summary>
        public void Run()
        {
            Stop();

            if (m_Graph == null || m_Npc == null)
            {
                Debug.LogWarning($"[NPC] {name}: у NpcGraphRunner не назначен граф или бот.", this);
                return;
            }

            m_Cts = new CancellationTokenSource();
            RunAsync(m_Cts.Token).Forget();
        }

        /// <summary>Остановить граф совсем: следующий запуск - с начала.</summary>
        public void Stop()
        {
            CancelRun();
            m_Runner = null;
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
                m_Runner = runner;
                TakeSnapshot();

                if (m_DebugLog)
                {
                    Debug.Log($"[NPC] {m_Npc.name}: граф '{m_Graph.GraphName}' запущен.", this);
                }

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
