using System;
using Game.Scripts.Contracts;
using Game.Scripts.NPC.Behaviours.Common;
using Game.Scripts.NPC.Behaviours.Common.Controllers;
using Game.Scripts.NPC.Runtime.Core;
using Game.Scripts.NPC.Runtime.States;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.HoleFace.Controllers
{
    /// <summary>
    /// Поведение HoleFace в магазине (слова владельца; память, подозрение, слух и маршрут к игроку согласованы с ним;
    /// пункты 8 и 9 - по его просьбе сделать бота ещё сложнее): ходит по залу и проверяет, выбирает ли игрок букет - смотрит ли на букет (прицел, не окно подбора).
    ///  1. Увидел игрока, который не смотрит на букет, - останавливается и даёт ему Notice Seconds навестись на букет;
    ///     навёлся - расслабляется и идёт дальше.
    ///  2. Не навёлся - медленно крадётся к игроку (Approach Speed); навёлся за Approach Seconds - бот подходит и
    ///     осматривает его Inspect Seconds, потом разворачивается и идёт дальше.
    ///  3. Не навёлся ни за первое, ни за второе время или отвёл взгляд от букета после него - погоня, чтобы убить.
    ///     Теряет игрока, только если не видел его Lose After Seconds. Игрок забежал за угол, и бот, снова увидев его, в
    ///     первые Chase Look Seconds застал его глядящим на букет - погоня кончается, бот подходит и осматривает его, как в
    ///     пункте 2 (HoleFaceChaseTruce).
    ///  4. Игрок ушёл из виду до конца первого или второго времени - бот помнит его Memory Seconds: стоит лицом туда, где
    ///     видел его последним (или идёт туда), и отсчёт не сбрасывается. Снова увидел - продолжает с того же места (время
    ///     вышло, а игрок не смотрит на букет - сразу следующий шаг). Не увидел (или погоня его потеряла) - бежит туда, где
    ///     видел его последним; там видит - всё сначала; не видит - осматривается Look Around Seconds, потом Search Seconds
    ///     тщательно обходит небольшую область вокруг (поиск), потом - обычный обход.
    ///  5. Подозрение: каждая встреча и каждый законченный осмотр сокращают первое и второе время следующих встреч на
    ///     Suspicion Step (не больше Suspicion Max Steps раз); в спокойном обходе спадает по шагу за Suspicion Decay Seconds.
    ///     Новая игра и пойманный игрок - всё сначала.
    ///  6. Слух: спокойный бот (обход, поиск, осмотр по сторонам) не видит игрока, но слышит его бег (расстояние - у
    ///     PlayerNoiseController на игроке) - бежит на звук, как в пункте 4.
    ///  7. Обходит зал рядом с игроком (Prowl Settings): большую часть времени он неподалёку, время от времени проходит там,
    ///     откуда игрока видно, и подходит к нему самому; остальное время - по дальним точкам маршрута (HoleFaceProwl).
    ///  8. Букет не спасает дважды подряд: увидев взгляд на тот же букет, что и в прошлый раз, бот не проходит мимо - нужен
    ///     другой (HoleFaceBouquetCheck).
    ///  9. Нарастание: с каждым букетом на столе (SetDeliveredBouquets) первое и второе время короче, подход и погоня быстрее
    ///     (Stages). Скорость обхода не меняется: быстрее 1.7 м/с аниматор включает бег.
    /// Тип бота - агрессия "Ручное переключение", не агрессивный на старте: агрессия включается погоней и снимается, когда
    /// бот потерял игрока. Команды режиссёра магазина: Activate, Freeze, Resume, Vanish, LeaveOutOfSight.
    /// </summary>
    [JDIMonoController]
    public class HoleFaceBehaviour : NpcBehaviourModule, IUpdateSequence
    {
        [Header("Проверка: игрок смотрит на букет")]
        [Tooltip("Букеты, на которые должен смотреть игрок (каталог букетов мини-игры).")]
        [SerializeField] private ItemCategorySO m_Bouquets;

        [Header("1. Заметил игрока")]
        [Tooltip("Сколько секунд бот стоит и ждёт, наведётся ли игрок на букет.")]
        [SerializeField, Min(0f)] private float m_NoticeSeconds = 1.5f;
        [Tooltip("Ключ анимации/звука: остановился, смотрит на игрока.")]
        [SerializeField] private string m_NoticeKey = "Notice";

        [Header("2. Идёт к игроку")]
        [Tooltip("Сколько секунд от начала подхода у игрока, чтобы навестись на букет.")]
        [SerializeField, Min(0f)] private float m_ApproachSeconds = 1.5f;
        [Tooltip("С какой скоростью крадётся к игроку, м/с. Анимация ходьбы рассчитана примерно на 0.37 м/с: быстрее - ноги " +
                 "начнут скользить.")]
        [SerializeField, Min(0.05f)] private float m_ApproachSpeed = 0.4f;
        [Tooltip("На каком расстоянии от игрока (м) бот останавливается и осматривает его.")]
        [SerializeField, Min(0f)] private float m_InspectDistance = 1.5f;
        [Tooltip("Ключ анимации/звука: крадётся к игроку (скорость - Approach Speed).")]
        [SerializeField] private string m_ApproachKey = "Approach";

        [Header("Осматривает игрока")]
        [Tooltip("Сколько секунд осматривает игрока, прежде чем уйти.")]
        [SerializeField, Min(0f)] private float m_InspectSeconds = 7f;
        [Tooltip("Ключ анимации/звука осмотра.")]
        [SerializeField] private string m_InspectKey = "Inspect";

        [Header("3. Погоня")]
        [Tooltip("Погоня теряет игрока, если не видела его столько секунд подряд.")]
        [SerializeField, Min(0f)] private float m_LoseAfterSeconds = 30f;
        [Tooltip("Игрок забежал за угол, и бот увидел его снова: столько секунд он, не переставая бежать, следит, смотрит ли " +
                 "игрок на букет. Смотрит - погоня кончается, бот подходит и осматривает его. 0 - не прощает.")]
        [SerializeField, Min(0f)] private float m_ChaseLookSeconds = 0.6f;
        [Tooltip("Не видел игрока меньше стольких секунд - не терял его (игрок мелькнул за краем полки): не прощает.")]
        [SerializeField, Min(0f)] private float m_ChaseHiddenSeconds = 0.25f;

        [Header("4. Потерял игрока")]
        [Tooltip("До погони: сколько секунд бот помнит игрока, которого не видит (первое и второе время не сбрасываются).")]
        [SerializeField, Min(0f)] private float m_MemorySeconds = 1.5f;
        [Tooltip("Сколько секунд осматривается там, где видел игрока последним.")]
        [SerializeField, Min(0f)] private float m_LookAroundSeconds = 5f;
        [Tooltip("На сколько градусов поворачивается влево и вправо, осматриваясь.")]
        [SerializeField, Range(0f, 180f)] private float m_LookAroundAngle = 60f;
        [Tooltip("За сколько секунд поворачивается влево, вправо и обратно.")]
        [SerializeField, Min(0.5f)] private float m_LookAroundPeriod = 5f;
        [Tooltip("Ключ анимации/звука, с которым он стоит, осматриваясь.")]
        [SerializeField] private string m_LookAroundKey = "Idle";
        [Tooltip("Сколько секунд тщательно обходит небольшую область вокруг этого места (поиск, радиус - из типа бота), " +
                 "потом - обычный обход.")]
        [SerializeField, Min(0f)] private float m_SearchSeconds = 20f;

        [Header("5. Подозрение (с каждой встречей времени меньше)")]
        [Tooltip("Сколько шагов подозрения копится самое большее. 0 - подозрения нет.")]
        [SerializeField, Min(0)] private int m_SuspicionMaxSteps = 4;
        [Tooltip("На какую долю каждый шаг сокращает первое и второе время (0.06 - на 6%).")]
        [SerializeField, Range(0f, 1f)] private float m_SuspicionStep = 0.06f;
        [Tooltip("Короче этой доли от полного время не становится.")]
        [SerializeField, Range(0f, 1f)] private float m_SuspicionMinScale = 0.35f;
        [Tooltip("За сколько секунд спокойного обхода спадает один шаг.")]
        [SerializeField, Min(0.1f)] private float m_SuspicionDecaySeconds = 40f;

        [Header("6. Слух")]
        [Tooltip("Звук выше или ниже бота больше чем на столько метров - с другого этажа, он его не слышит. На каком " +
                 "расстоянии слышно игрока - у PlayerNoiseController на игроке.")]
        [SerializeField, Min(0f)] private float m_HearingMaxHeight = 2f;

        [Header("7. Обход рядом с игроком")]
        [SerializeField] private HoleFaceProwlSettings m_ProwlSettings = new()
        {
            NearDistance = 7f,
            NearShare = 0.8f,
            SightSeconds = 15f,
            VisitSeconds = 60f,
            Spread = 0.2f
        };

        [Header("8. Букет не спасает дважды подряд")]
        [Tooltip("Игрок отвёл взгляд от спасшего его букета дольше чем на столько секунд - в следующий раз этот букет не " +
                 "засчитывается, нужен другой. Меньше - прицел дрогнул: букет ещё спасает.")]
        [SerializeField, Min(0f)] private float m_BouquetAwaySeconds = 0.5f;

        [Header("9. Нарастание (с каждым букетом на столе)")]
        [Tooltip("Строка 0 - на столе один букет, строка 1 - два. Пока букетов нет - Approach Speed выше, " +
                 "скорость погони - из типа бота. Пусто - бот не меняется.")]
        [SerializeField] private HoleFaceStage[] m_Stages =
        {
            new() { WindowScale = 0.93f, ApproachSpeed = 0.45f, ChaseSpeed = 4.5f },
            new() { WindowScale = 0.87f, ApproachSpeed = 0.55f, ChaseSpeed = 4.7f }
        };

        [Header("Уход за угол (игрок выиграл)")]
        [Tooltip("В каком радиусе (м) бот ищет место, которого игрок не видит, чтобы уйти туда.")]
        [SerializeField, Min(1f)] private float m_LeaveRadius = 12f;

        [Inject] private IPlayerItemGaze m_Gaze;
        [Inject] private IPlayerNoise m_Noise;

        // Сколько раз пробовать случайную точку, чтобы уйти за угол.
        private const int LeavePointAttempts = 16;
        private const string LeavePointKey = "HoleFace/Leave";

        private readonly CompositeDisposable m_Disposables = new();
        private PlayerSightCheck m_PlayerSight;
        private NpcSuspicion m_Suspicion;
        private HoleFaceBouquetCheck m_BouquetCheck;
        private HoleFaceEscalation m_Escalation;
        private HoleFaceChaseTruce m_Truce;
        private HoleFaceProwl m_Prowl;
        private int m_DeliveredBouquets;
        private bool m_IsLeaving;

        /// <summary>Бот уходит за угол и исчезнет, как только игрок перестанет его видеть.</summary>
        public bool IsLeaving => m_IsLeaving;

        protected override void RegisterOwnStates(NpcStateMachine stateMachine, NpcBlackboard blackboard)
        {
            if (m_Gaze == null)
            {
                Debug.LogWarning($"[NPC] '{name}': в сцене нет взгляда игрока (IPlayerItemGaze, PlayerItemGazeController) - " +
                                 "HoleFace считает, что игрок на букеты не смотрит.", this);
            }

            if (m_Bouquets == null)
            {
                Debug.LogWarning($"[NPC] '{name}': у HoleFace не задан каталог букетов - игрок для него на букеты не смотрит.", this);
            }

            if (m_Noise == null)
            {
                Debug.LogWarning($"[NPC] '{name}': в сцене нет шума игрока (IPlayerNoise, PlayerNoiseController) - " +
                                 "HoleFace игрока не слышит.", this);
            }

            m_BouquetCheck = new HoleFaceBouquetCheck(m_Gaze, m_Bouquets, m_BouquetAwaySeconds);
            var check = m_BouquetCheck;
            var hearing = new NpcHearing(m_Noise, transform, m_HearingMaxHeight).AddTo(m_Disposables);
            m_Suspicion = new NpcSuspicion(m_SuspicionMaxSteps, m_SuspicionStep, m_SuspicionMinScale, m_SuspicionDecaySeconds)
                .AddTo(m_Disposables);
            var noticeWindow = new NpcCheckWindow(m_NoticeSeconds, m_MemorySeconds, m_Suspicion);
            var approachWindow = new NpcCheckWindow(m_ApproachSeconds, m_MemorySeconds, m_Suspicion);
            m_Escalation = new HoleFaceEscalation(CreateStartStage(blackboard), m_Stages);
            ApplyStage();
            m_Truce = new HoleFaceChaseTruce(check, m_ChaseHiddenSeconds, m_ChaseLookSeconds);
            m_Prowl = new HoleFaceProwl(new HoleFaceHall(blackboard), m_ProwlSettings, () => UnityEngine.Random.value);

            stateMachine.Register(new HoleFacePatrolState(check, hearing, m_Prowl));
            stateMachine.Register(new HoleFaceChaseState(m_Escalation, m_Truce));
            stateMachine.Register(new NpcNoticeState(check, noticeWindow, m_NoticeKey));
            stateMachine.Register(new NpcApproachState(check, approachWindow, m_InspectDistance,
                () => m_Escalation.Current.ApproachSpeed, m_ApproachKey));
            stateMachine.Register(new NpcInspectState(check, m_InspectSeconds, m_InspectKey));
            stateMachine.Register(new HoleFaceGoToLastSeenState(m_Truce, check, NpcPace.Chase, m_LookAroundSeconds,
                m_LookAroundAngle, m_LookAroundPeriod, m_LookAroundKey, NpcStateId.Search));
            stateMachine.Register(new HoleFacePerformState(m_Truce, check, m_LookAroundKey, hearing));
            stateMachine.Register(new HoleFaceSearchState(check, hearing, m_Truce, m_SearchSeconds, m_LoseAfterSeconds));

            float height = blackboard.Agent != null ? blackboard.Agent.height : 1.8f;
            m_PlayerSight = new PlayerSightCheck(transform, height, () => Blackboard?.PlayerTransform);
            TrackSuspicion();
        }

        protected override void OnDestroy()
        {
            m_Disposables.Dispose();
            base.OnDestroy();
        }

        /// <summary>Мини-игра началась: бот оживает и спокойно обходит зал.</summary>
        public void Activate()
        {
            m_IsLeaving = false;

            if (!gameObject.activeSelf)
            {
                gameObject.SetActive(true);
            }

            if (!IsReady(nameof(Activate)))
            {
                return;
            }

            ForgetPlayer();
            Npc.SetAggressive(false);
            Npc.ForcePatrol();
        }

        /// <summary>Нарастание: на столе столько букетов.</summary>
        public void SetDeliveredBouquets(int count)
        {
            m_DeliveredBouquets = count;

            // Бот ещё не запущен - ступень возьмётся при запуске.
            if (m_Escalation != null)
            {
                ApplyStage();
            }
        }

        /// <summary>Нагнетание: бот замирает, где стоит, и на игрока не реагирует.</summary>
        public void Freeze()
        {
            if (!IsReady(nameof(Freeze)))
            {
                return;
            }

            m_IsLeaving = false;
            Npc.SetAggressive(false);
            Npc.ForceIdle();
        }

        /// <summary>Снова ходит по залу, спокойно (обход - с ближайшей точки).</summary>
        public void Resume()
        {
            if (!IsReady(nameof(Resume)))
            {
                return;
            }

            Npc.SetAggressive(false);
            Npc.LoseInterest();
        }

        /// <summary>Исчезает сразу (погас свет - игрок проиграл).</summary>
        public void Vanish()
        {
            m_IsLeaving = false;
            ForgetPlayer();
            Npc.Despawn();
        }

        /// <summary>
        /// Уходит за угол и исчезает (игрок выиграл): идёт к ближайшему месту за укрытием (стена, шкаф между ним и игроком)
        /// и исчезает, как только игрок перестал его видеть. Игрок его уже не видит - исчезает сразу.
        /// </summary>
        public void LeaveOutOfSight()
        {
            if (!IsReady(nameof(LeaveOutOfSight)))
            {
                return;
            }

            Npc.SetAggressive(false);

            if (!m_PlayerSight.IsMet)
            {
                Vanish();
                return;
            }

            m_IsLeaving = true;

            // Укрытия рядом нет - уходит подальше от игрока; на игрока по пути не реагирует (идёт по команде, MoveTo) и
            // исчезает, когда игрок отвернётся.
            if (TryFindLeavePoint(out var point))
            {
                Npc.MoveTo(point, null, NpcPace.Calm, LeavePointKey);
                return;
            }

            Npc.ForceIdle();
        }

        public void CustomUpdate()
        {
            if (!isActiveAndEnabled || !Npc.IsInitialized)
            {
                return;
            }

            if (m_IsLeaving && !m_PlayerSight.IsMet)
            {
                Npc.LogDebug("ушёл из виду - исчез");
                Vanish();
                return;
            }

            if (Npc.CurrentState == Blackboard.CalmState && !Blackboard.IsAggressive)
            {
                m_Suspicion.CoolDown(Time.deltaTime);

                if (Npc.CanSeePlayer)
                {
                    m_BouquetCheck.AcceptGazed();
                }
            }

            m_BouquetCheck.Tick(Time.deltaTime);

            // Стоит по команде режиссёра (Idle) - это время в долю "рядом с игроком" не идёт.
            if (Npc.CurrentState != NpcStateId.Idle)
            {
                m_Prowl.TrackDistance(Npc.DistanceToPlayer, Time.deltaTime);
            }
        }

        private HoleFaceStage CreateStartStage(NpcBlackboard blackboard)
        {
            return new HoleFaceStage
            {
                WindowScale = 1f,
                ApproachSpeed = m_ApproachSpeed,
                ChaseSpeed = blackboard.Definition.ChaseSpeed
            };
        }

        private void ApplyStage()
        {
            m_Escalation.SetDelivered(m_DeliveredBouquets);
            m_Suspicion.BaseScale = m_Escalation.Current.WindowScale;
        }

        private void ForgetPlayer()
        {
            m_Suspicion?.Reset();
            m_BouquetCheck?.Reset();
            m_Prowl?.Reset();
        }

        private void TrackSuspicion()
        {
            State
                .Pairwise()
                .Subscribe(change => OnStateChanged(change.Previous, change.Current))
                .AddTo(m_Disposables);

            var npc = Npc;
            Observable.FromEvent(handler => npc.PlayerKilled += handler, handler => npc.PlayerKilled -= handler)
                .Subscribe(_ => ForgetPlayer())
                .AddTo(m_Disposables);

            m_Suspicion.Steps
                .Skip(1)
                .Subscribe(steps => Npc.LogDebug($"подозрение: {steps} из {m_SuspicionMaxSteps}"))
                .AddTo(m_Disposables);
        }

        private void OnStateChanged(NpcStateId from, NpcStateId to)
        {
            if (to == Blackboard.CalmState || to == NpcStateId.Notice || to == NpcStateId.Approach || to == NpcStateId.Idle)
            {
                m_Truce.End();
            }

            if (to == NpcStateId.Approach || to == NpcStateId.Chase)
            {
                m_Prowl.PostponeVisit();
            }

            if (to == NpcStateId.Notice)
            {
                m_Suspicion.BeginEncounter();
                return;
            }

            // Осмотр дошёл до конца: сорванный кончается погоней или поиском игрока.
            if (from == NpcStateId.Inspect && to == Blackboard.CalmState)
            {
                m_Suspicion.AddStep();
            }
        }

        private bool IsReady(string command)
        {
            if (Npc.IsInitialized)
            {
                return true;
            }

            Debug.LogWarning($"[NPC] '{name}': HoleFace ещё не запущен - команда '{command}' не выполнена.", this);
            return false;
        }

        // Куда уйти: ближайшая к боту из случайных точек NavMesh вокруг него, загороженная от глаз игрока (стеной, шкафом), -
        // не ближе к игроку, чем бот сейчас (уходит, а не обходит игрока за спину); таких нет - самая далёкая от игрока.
        private bool TryFindLeavePoint(out Vector3 point)
        {
            point = transform.position;
            float height = Npc.Agent != null ? Npc.Agent.height : 1.8f;
            var player = Blackboard?.PlayerTransform;
            var from = player != null ? player.position : transform.position;
            float botAway = (transform.position - from).sqrMagnitude;
            Func<Vector3, bool> isNotTowardPlayer = candidate => (candidate - from).sqrMagnitude >= botAway;
            float nearestCovered = float.MaxValue;
            float farthestOpen = -1f;
            bool isCovered = false;
            bool isFound = false;

            for (int i = 0; i < LeavePointAttempts; i++)
            {
                if (!NpcNavigation.TryGetRandomReachablePoint(Npc.Agent, transform.position, m_LeaveRadius, 1f, isNotTowardPlayer,
                        out var candidate))
                {
                    continue;
                }

                if (PlayerSightCheck.IsHiddenFromPlayer(candidate + Vector3.up * height, transform, player)
                    && PlayerSightCheck.IsHiddenFromPlayer(candidate + Vector3.up * (height * 0.6f), transform, player))
                {
                    float distance = (candidate - transform.position).sqrMagnitude;

                    if (distance < nearestCovered)
                    {
                        nearestCovered = distance;
                        point = candidate;
                        isCovered = true;
                        isFound = true;
                    }

                    continue;
                }

                float away = (candidate - from).sqrMagnitude;

                if (!isCovered && away > farthestOpen)
                {
                    farthestOpen = away;
                    point = candidate;
                    isFound = true;
                }
            }

            return isFound;
        }
    }
}
