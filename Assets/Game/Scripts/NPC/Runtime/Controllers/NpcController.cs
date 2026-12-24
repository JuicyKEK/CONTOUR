using System;
using Cysharp.Threading.Tasks;
using Game.Scripts.Enemies;
using Game.Scripts.InfectionZone.Runtime.Interfaces;
using Game.Scripts.InteractionObjects.Interfaces;
using Game.Scripts.LocationScene.Runtime.Interfaces;
using Game.Scripts.NPC.Runtime.AggressionSources;
using Game.Scripts.NPC.Runtime.Core;
using Game.Scripts.NPC.Runtime.Data;
using Game.Scripts.NPC.Runtime.Interfaces;
using Game.Scripts.NPC.Runtime.States;
using Game.Scripts.Player.External.Controllers;
using GBS;
using JuicyDI;
using JuicyDI.Attributes;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Events;

namespace Game.Scripts.NPC.Runtime.Controllers
{
    /// <summary>
    /// Единый контроллер поведения бота на FSM. Один и тот же класс обслуживает
    /// любой тип NPC - вся разница задаётся ассетом <see cref="NpcTypeDefinitionSO"/>
    /// (скорости, агрессия и шкала злости, восприятие, атака, поиск, двери) и сценными ссылками
    /// (маршрут, облики, запасы, граф бота).
    ///
    /// Поведение "само по себе": спокойное (обход маршрута/роль мимика) -> увидел игрока и агрессивен ->
    /// погоня -> атака (удар или убийство) / потерял из виду -> добежал до места, где видел последним ->
    /// поиск вокруг -> при высоком заражении поиск по всей зоне -> не нашёл - снова спокойное поведение.
    ///
    /// Управление "снаружи":
    ///  - публичные no-op методы Force*/SetAggressive*/MoveTo/... - их удобно вызывать из инспектора
    ///    (UnityEvent на StoryEventChannelListener, StorySceneReactions, триггерах);
    ///  - свой граф бота (<see cref="NpcGraphRunner"/> + шаги графа "NPC/...") - для ботов со сценой
    ///    (сотрудник газовой службы, неявный мимик у будки).
    ///
    /// Погоня по команде сюжета: ForceHunt - сюжетная погоня (бот всегда знает, где игрок, и сам её не бросает).
    /// SetRelentless(true) (шаг графа "NPC/Set Relentless") - погоня, которая не сбрасывается: возврат к спокойному
    /// поведению (после рыка, удара, поиска) сюжетную погоню не снимает. Запертая дверь на пути к игроку -
    /// стоит у неё и стучит (NpcChaseState). Снимается SetRelentless(false), LoseInterest, ForcePatrol и Despawn; в сейв
    /// не пишется.
    ///
    /// Удар и убийство бот только сообщает (сигналы сюжета, события ниже); последствия решает сюжет.
    /// Исключение - галочка "вернуть к последнему сохранению" при убийстве.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(150)]
    public class NpcController : MonoBehaviour, ISequence, IUpdateSequence
    {
        [Header("Конфигурация типа бота")]
        [SerializeField] private NpcTypeDefinitionSO m_Definition;

        [Header("Компоненты")]
        [SerializeField] private NavMeshAgent m_Agent;
        [Tooltip("Animator модели. Если есть NpcAppearance - берётся Animator текущего облика.")]
        [SerializeField] private Animator m_Animator;
        [Tooltip("Источник звуков действий по ключу (как раньше).")]
        [SerializeField] private AudioSource m_AudioSource;
        [Tooltip("Источник шагов. Пусто - бот создаст свой (3D-звук).")]
        [SerializeField] private AudioSource m_FootstepSource;
        [Tooltip("Источник голоса (сопение, рык...). Пусто - бот создаст свой (3D-звук).")]
        [SerializeField] private AudioSource m_VoiceSource;
        [Tooltip("Облики бота (мимик: человек/монстр). Пусто - ищется на этом объекте; может не быть вовсе.")]
        [SerializeField] private NpcAppearance m_Appearance;

        [Header("Патрулирование")]
        [SerializeField] private NpcPatrolRoute m_PatrolRoute;

        [Header("Дверные проёмы")]
        [Tooltip("Проходить дверные проёмы (NpcDoorway) анимациями прохода из профиля анимаций бота. Выключено - бот идёт " +
                 "через проём, как шёл до него: той же походкой (шаг, бег), по NavMesh.")]
        [SerializeField] private bool m_UseDoorwayAnimations = true;

        [Header("Связи NavMesh")]
        [Tooltip("Обычные связи NavMesh (NavMeshLink без NpcClimbLink - например вход из подъезда в ЖК) бот проходит своим " +
                 "ходом: со своей скоростью и разгоном, шагом или бегом, как по полу. Выключено - связь проходит агент " +
                 "(NavMeshAgent) сам: рывком, примерно в 2,35 раза быстрее скорости бота.")]
        [SerializeField] private bool m_WalkNavMeshLinks;

        [Header("Захват")]
        [Tooltip("Игрок в досягаемости захвата (Catch Distance, по высоте в допуске) и луч от груди бота до игрока не " +
                 "задевает окружение - бот в погоне хватает сразу: проход проёма, перелезание и проход по связи NavMesh " +
                 "не начинает, а начатый прерывает. И нападает, только когда этот луч ничего не задевает. Выключено - как " +
                 "раньше: проход доводится до конца, нападает по расстоянию и высоте.")]
        [SerializeField] private bool m_GrabAtOnce;

        [Header("Поворот")]
        [Tooltip("Бот сам разворачивается лицом по ходу со скоростью поворота агента (NavMeshAgent Angular Speed). " +
                 "Выключено - разворачивает NavMeshAgent: он доворачивает тело с запаздыванием, и после поворота пути " +
                 "бот ещё с полметра идёт боком.")]
        [SerializeField] private bool m_FaceMoveDirection;

        [Header("Старт")]
        [SerializeField] private NpcStateId m_InitialState = NpcStateId.Patrol;
        [Tooltip("Спокойное поведение: в это состояние бот возвращается, не найдя игрока, или когда агрессию сняли " +
                 "(мимик - Patrol по точкам своей роли, монстр - Patrol по обходу, сотрудник - Idle).")]
        [SerializeField] private NpcStateId m_CalmState = NpcStateId.Patrol;

        [Header("Поиск по всей зоне")]
        [Tooltip("Область поиска 'по всей зоне'. Пусто - территория зоны заражения бота (её InfectionZoneAreaTrigger).")]
        [SerializeField] private NpcSearchArea m_SearchArea;

        [Header("Сюжетные сигналы (все опциональны)")]
        [Tooltip("Сигнал сюжета в момент, когда бот догнал и схватил игрока - при любой удачной атаке (удар или убийство).")]
        [SerializeField, StoryKey(StoryKeyKind.Signal)] private string m_PlayerCaughtSignal;
        [Tooltip("Сигнал сюжета: бот ударил игрока (атака 'Удар').")]
        [SerializeField, StoryKey(StoryKeyKind.Signal)] private string m_PlayerHitSignal;
        [Tooltip("Сигнал сюжета: бот убил игрока (атака 'Убийство').")]
        [SerializeField, StoryKey(StoryKeyKind.Signal)] private string m_PlayerKilledSignal;
        [Tooltip("Сигнал сюжета в момент начала преследования (полезно для катсцен/скримеров).")]
        [SerializeField, StoryKey(StoryKeyKind.Signal)] private string m_ChaseStartedSignal;

        [Header("События сцены")]
        [Tooltip("Бот ударил игрока - например затемнение и толчок камеры.")]
        [SerializeField] private UnityEvent m_OnPlayerHit;
        [Tooltip("Бот убил игрока.")]
        [SerializeField] private UnityEvent m_OnPlayerKilled;

        [Header("Смерть игрока")]
        [Tooltip("Бот подошёл на расстояние удара (атака 'Убийство') - у игрока сразу отбирается управление (движение, " +
                 "обзор, взаимодействие), камера поворачивается к боту, бот играет поедание ('Kill').")]
        [SerializeField] private bool m_CapturePlayerOnKill = true;
        [Tooltip("Бот подошёл ударить игрока (атака 'Удар') - как при убийстве: у игрока с начала замаха отбирается управление " +
                 "(движение, обзор, взаимодействие), камера поворачивается к боту, удар попадает. Управление возвращает сюжет: " +
                 "реакция сцены 'Player/ReleaseCapture' (PlayerCaptureController.Release).")]
        [SerializeField] private bool m_CapturePlayerOnHit;
        [Tooltip("Анимации убийства игрока (состояния аниматора из профиля анимаций бота), из которых при поимке берётся " +
                 "случайная, если ей хватает места. Ничего не отмечено - случайная из всех анимаций убийства профиля, как " +
                 "раньше. Ни одной не хватает места - берётся та, где места больше всего. Отмеченных нет в профиле текущего " +
                 "облика - бот играет действие 'Kill'. Выключенная в профиле (Use) не берётся никогда.")]
        [SerializeField] private string[] m_KillAnimations = Array.Empty<string>();
        [Tooltip("После поедания - затемнение экрана и возврат к последнему сохранению (через IPlayerCheckpointService). " +
                 "С поимки и до загрузки бот не выполняет команд сюжета, графа и триггеров. " +
                 "Выключите, если смерть показывает сюжет сам (тогда он же возвращает управление: PlayerCaptureController.Release).")]
        [SerializeField] private bool m_ReturnToLastSaveOnKill = true;
        [Tooltip("Сколько секунд длится поедание до затемнения.")]
        [SerializeField, Min(0f)] private float m_ReturnToLastSaveDelay = 3f;
        [Tooltip("Сколько секунд экран темнеет перед загрузкой.")]
        [SerializeField, Min(0f)] private float m_KillFadeDuration = 1.2f;
        [Tooltip("Сохранений нет (сцена запущена сама по себе, без ядра игры, - например тестовая) - перезагрузить сцену.")]
        [SerializeField] private bool m_ReloadSceneWithoutSave = true;
        [Tooltip("Через сколько секунд после убийства бот возвращается к спокойному поведению (если сюжет не дал ему " +
                 "другую команду). 0 - стоит, пока не придёт команда. Нужно, когда смерть показывает сюжет без перезагрузки.")]
        [SerializeField, Min(0f)] private float m_CalmDownAfterKillDelay;

        [Header("Зона заражения")]
        [Tooltip("Компонент, реализующий IInfectionZone - зона бота (агрессия от заражения, шкала злости, поиск по зоне). " +
                 "Пусто - зона определяется по триггеру зоны (InfectionZoneAreaTrigger), в котором стоит бот.")]
        [SerializeField] private MonoBehaviour m_InfectionZoneSource;

        [Header("Отладка")]
        [Tooltip("Писать в консоль смену состояний и события бота ([NPC] ...).")]
        [SerializeField] private bool m_DebugLog;

        [Inject] private IPlayerLocator m_PlayerLocator;

        private readonly NpcAnimatorDriver m_AnimatorDriver = new();
        private readonly NpcDoorwayTraversal m_Doorway = new();
        private readonly NpcClimbLinkTraversal m_Climb = new();
        private readonly NpcNavMeshLinkWalk m_LinkWalk = new();

        private NpcBlackboard m_Blackboard;
        private NpcStateMachine m_StateMachine;
        private NpcPerception m_Perception;
        private NpcAudioPlayer m_Audio;
        private IPlayerCapture m_PlayerCapture;
        private ManualAggressionSource m_ManualAggressionSource; // валиден только при AggressionMode = Manual
        private AngerMeterAggressionSource m_AngerMeter;          // валиден только при AggressionMode = AngerMeter
        private float m_CurrentSpeed;
        private MonsterHeadLook m_HeadLook;                       // поворот головы к игроку (если есть на модели)
        private bool m_WasHeadLookEnabled;                        // был ли он включён до анимации убийства
        private MonsterReachAim m_ReachAim;                       // верх тела к игроку, когда тянет руки не вставая (если есть на модели)

        // Поза на точке (SnapToPoint): модель стоит точно в точке вне NavMesh, агент - на ближайшем месте NavMesh.
        private const float PoseBlendSeconds = 0.35f;
        // Бот уже почти в начале анимации (дошёл до точки перед дверью): не дальше этого (м) и не больше этого (градусов).
        private const float NearPoseDistance = 0.3f;
        private const float NearPoseDegrees = 20f;
        // Проверка места под анимацию убийства: шар такого радиуса на этих высотах (м над полом) и запас по длине.
        private const float KillSpaceRadius = 0.25f;
        private const float KillSpaceMargin = 0.3f;
        // Лицом по ходу: медленнее этого (м/с) бот стоит - направление скорости не берётся.
        private const float FaceMinSpeed = 0.1f;
        // Грудь бота для луча "между ботом и игроком нет препятствий" - доля высоты агента.
        private const float ChestHeightFraction = 0.75f;
        private static readonly RaycastHit[] s_LineHits = new RaycastHit[16];
        private Transform m_LinePlayer;
        private CharacterController m_LinePlayerBody;
        private static readonly float[] s_KillSpaceHeights = { 0.4f, 1.1f };
        // Проверка места под бросок: тело игрока ниже этого над полом не проверяется (порожки, мусор на полу).
        private const float ThrowFloorClearance = 0.05f;
        private float m_PoseBlendSeconds = PoseBlendSeconds;
        private bool m_IsPosed;
        private bool m_IsPoseReturning;
        private float m_PoseBlend = 1f;
        private Vector3 m_PoseFromPosition;
        private Quaternion m_PoseFromRotation;
        private Vector3 m_PoseToPosition;
        private Quaternion m_PoseToRotation;
        private bool m_IsKilling;                                 // играет анимацию убийства от первого лица
        private bool m_IsAwaitingReload;                          // убил игрока, дальше загрузка сохранения: команд не выполняет
        private bool m_IsGrabbingOnSlope;                         // хватает посреди перелезания на другой этаж: пол наклонный
        private IPlayerThrow m_PlayerThrow;
        // Осмотреться (LookAround): пока идёт это действие, корпус поворачивается влево-вправо от исходного поворота.
        private int m_LookAroundSerial;
        private Quaternion m_LookAroundRotation;
        private float m_LookAroundAngle;
        private float m_LookAroundPeriod;
        private float m_LookAroundTime;

        /// <summary>Смена состояния (from, to).</summary>
        public event Action<NpcStateId, NpcStateId> StateChanged;
        public event Action PlayerHit;
        public event Action PlayerKilled;

        public bool IsInitialized => m_StateMachine != null;
        public NpcTypeDefinitionSO Definition => m_Definition;
        public NpcStateId CurrentState => m_StateMachine?.CurrentStateId ?? m_InitialState;
        public bool IsAggressive => m_Blackboard != null && m_Blackboard.IsAggressive;
        public bool IsHunting => m_Blackboard != null && m_Blackboard.IsHunting;
        public bool IsRelentless => m_Blackboard != null && m_Blackboard.IsRelentless;
        public bool CanSeePlayer => m_Blackboard != null && m_Blackboard.CanSeePlayer;
        public float DistanceToPlayer => m_Blackboard?.DistanceToPlayer ?? float.MaxValue;
        public IInfectionZone Zone => m_Blackboard?.Zone;
        public NpcSearchArea SearchArea => m_SearchArea;
        public NpcAppearance Appearance => m_Appearance;
        public NavMeshAgent Agent => m_Agent;

        /// <summary>Игрока уже схватили (этот или другой бот) - новых атак нет.</summary>
        public bool IsPlayerCaptured => PlayerCapture != null && PlayerCapture.IsCaptured;

        /// <summary>Галочка "Хватать сразу" (m_GrabAtOnce).</summary>
        public bool GrabAtOnce => m_GrabAtOnce;

        /// <summary>Галочка "Обычные связи NavMesh своим ходом" (m_WalkNavMeshLinks).</summary>
        public bool WalkNavMeshLinks => m_WalkNavMeshLinks;

        private IPlayerCapture PlayerCapture => m_PlayerCapture ??= BinController.GetContext()?.GetBean<IPlayerCapture>();

        private IPlayerThrow PlayerThrow => m_PlayerThrow ??= BinController.GetContext()?.GetBean<IPlayerThrow>();

        /// <summary>Сколько секунд бот не видит игрока (0 - видит сейчас).</summary>
        public float TimeSincePlayerSeen => m_Blackboard?.TimeSincePlayerLastSeen ?? float.MaxValue;

        /// <summary>Сколько шагов бота прозвучало (для отладки и проверок).</summary>
        public int FootstepCount => m_Audio?.FootstepCount ?? 0;

        /// <summary>Шкала злости 0..1 (только для режима "Шкала злости", иначе 0).</summary>
        public float Anger => m_AngerMeter?.Anger.CurrentValue ?? 0f;

        /// <summary>Шкала злости заполнилась и бот шипит перед погоней.</summary>
        public bool IsThreatening => m_AngerMeter != null && m_AngerMeter.IsThreatening.CurrentValue;

        /// <summary>Бот стоит в позе на точке (SnapToPoint) или плавно в неё входит/из неё выходит.</summary>
        public bool IsPosed => m_IsPosed;

        /// <summary>Бот проходит дверной проём своей анимацией (NpcDoorway).</summary>
        public bool IsInDoorway => m_Doorway.IsActive;

        /// <summary>Бот перелезает по связи NavMesh своей анимацией (NpcClimbLink).</summary>
        public bool IsClimbing => m_Climb.IsActive;

        /// <summary>Где тело бота: посреди перелезания корень стоит в начале связи, а тело уже не там. Иначе - место корня.</summary>
        public Vector3 BodyPosition => m_Climb.BodyPosition(transform);

        /// <summary>Сколько секунд ещё идёт промежуточная анимация (садится, встаёт) до той, которую бот сейчас начинает.</summary>
        public float SecondsToNextAnimation => m_AnimatorDriver.SecondsToNextState;

        // Счётчики событий - по ним условия графа бота ждут "ударил", "дошёл" и т.п. после входа в ноду.
        public int HitCount { get; private set; }
        public int KillCount { get; private set; }
        public int ArrivedCount { get; private set; }
        public int InteractedCount { get; private set; }
        public int ActionFinishedCount { get; private set; }
        public int DoorBreakCount { get; private set; }
        public int ThrowCount { get; private set; }

        /// <summary>Номер последнего начатого действия на месте (PlayAction) и последнего доигравшего до конца.</summary>
        public int ActionSerial { get; private set; }
        public int FinishedActionSerial { get; private set; }
        public string LastArrivedPointKey { get; private set; }

        /// <summary>Профиль анимаций: свой у текущего облика, нет - у типа бота.</summary>
        private NpcAnimationProfileSO CurrentAnimations =>
            m_Appearance != null && m_Appearance.Current?.AnimationProfile != null
                ? m_Appearance.Current.AnimationProfile
                : m_Definition != null ? m_Definition.AnimationProfile : null;

        /// <summary>Профиль звуков: свой у текущего облика, нет - у типа бота.</summary>
        private NpcSoundProfileSO CurrentSounds =>
            m_Appearance != null && m_Appearance.Current?.SoundProfile != null
                ? m_Appearance.Current.SoundProfile
                : m_Definition != null ? m_Definition.SoundProfile : null;

        /// <summary>
        /// Скорость для шагов. В проёме скорость 0 (бота ведёт клип, не агент), поэтому беговому клипу прохода - порог бега
        /// из профиля звука, шаговому - 0 (шаг).
        /// </summary>
        private float FootstepSpeed =>
            m_Doorway.IsRunClip && m_Audio?.Profile != null ? m_Audio.Profile.RunSpeedThreshold : m_CurrentSpeed;

        public void MethodInit()
        {
        }

        public void MethodStart()
        {
            if (m_Definition == null)
            {
                Debug.LogError($"{nameof(NpcController)} on '{name}': NpcTypeDefinitionSO не назначен.", this);
                enabled = false;
                return;
            }

            if (m_Agent == null)
            {
                m_Agent = GetComponent<NavMeshAgent>();
            }

            m_Blackboard = new NpcBlackboard(this, m_Agent, m_Definition)
            {
                PlayerTransform = m_PlayerLocator?.PlayerTransform,
                PatrolRoute = m_PatrolRoute,
                CalmState = m_CalmState
            };

            m_Blackboard.Zone = ResolveZone();
            m_Blackboard.AggressionSource = CreateAggressionSource();
            m_Blackboard.AngerMeter = m_AngerMeter;
            m_Perception = new NpcPerception(transform, m_Definition);
            m_Audio = new NpcAudioPlayer(m_AudioSource, EnsureSource(ref m_FootstepSource, "Footsteps"), EnsureSource(ref m_VoiceSource, "Voice"));

            if (m_Appearance == null)
            {
                m_Appearance = GetComponent<NpcAppearance>();
            }

            if (m_Appearance != null)
            {
                m_Appearance.FormChanged += OnFormChanged;
            }

            BindForm();

            m_StateMachine = new NpcStateMachine(m_Blackboard);
            m_StateMachine.Register(new NpcIdleState());
            m_StateMachine.Register(new NpcObserveState());
            m_StateMachine.Register(new NpcPatrolState());
            m_StateMachine.Register(new NpcChaseState());
            m_StateMachine.Register(new NpcPanicState());
            m_StateMachine.Register(new NpcWanderState());
            m_StateMachine.Register(new NpcSearchState());
            m_StateMachine.Register(new NpcAttackState());
            m_StateMachine.Register(new NpcPerformState());
            m_StateMachine.Register(new NpcMoveToState());
            m_StateMachine.Register(new NpcThreatenState());
            m_StateMachine.Register(new NpcRoarState());
            m_StateMachine.Register(new NpcReachState());
            m_StateMachine.Register(new NpcGuardState());

            foreach (var provider in GetComponents<INpcStateProvider>())
            {
                provider.RegisterStates(m_StateMachine, m_Blackboard);
            }

            m_StateMachine.StateChanged += OnStateChanged;
            m_StateMachine.Start(m_InitialState);
        }

        private void OnEnable()
        {
            // Бот, выключенный на старте сцены (появляется по ходу сюжета), включился: заново выставить
            // агенту цель текущего состояния, а аниматору - анимацию.
            if (m_StateMachine == null)
            {
                return;
            }

            if (m_InfectionZoneSource == null)
            {
                m_Blackboard.Zone = ResolveZone();
            }

            m_AngerMeter?.SetStoryState(StorySignals.Current);
            m_AnimatorDriver.Restart();
            m_StateMachine.Reenter();
        }

        private void OnDisable()
        {
            m_Audio?.StopAll();
        }

        private void OnDestroy()
        {
            if (m_Appearance != null)
            {
                m_Appearance.FormChanged -= OnFormChanged;
            }

            (m_Blackboard?.AggressionSource as IDisposable)?.Dispose();
        }

        private IInfectionZone ResolveZone()
        {
            if (m_InfectionZoneSource != null)
            {
                if (m_InfectionZoneSource is IInfectionZone zone)
                {
                    return zone;
                }

                Debug.LogWarning($"{nameof(NpcController)} on '{name}': m_InfectionZoneSource не реализует IInfectionZone.", this);
            }

            return NpcZoneUtility.FindZoneAt(transform.position);
        }

        private INpcAggressionSource CreateAggressionSource()
        {
            switch (m_Definition.AggressionMode)
            {
                case NpcAggressionMode.Manual:
                    m_ManualAggressionSource = new ManualAggressionSource(m_Definition.StartsAggressive);
                    return m_ManualAggressionSource;

                case NpcAggressionMode.InfectionZoneLinked:
                    if (m_Blackboard.Zone == null)
                    {
                        Debug.LogWarning($"{nameof(NpcController)} on '{name}': AggressionMode = InfectionZoneLinked, но зона бота не найдена " +
                                         "(не задан m_InfectionZoneSource и бот не стоит в триггере зоны). Использую Fixed.", this);
                        return new FixedAggressionSource(m_Definition.StartsAggressive);
                    }

                    return new InfectionZoneAggressionSource(m_Blackboard.Zone, m_Definition.InfectionAggressionThreshold);

                case NpcAggressionMode.AngerMeter:
                    m_AngerMeter = new AngerMeterAggressionSource(m_Definition, StorySignals.Current);
                    return m_AngerMeter;

                default:
                    return new FixedAggressionSource(m_Definition.StartsAggressive);
            }
        }

        private AudioSource EnsureSource(ref AudioSource source, string objectName)
        {
            if (source != null)
            {
                return source;
            }

            var profile = CurrentSounds;
            var holder = new GameObject(objectName);
            holder.transform.SetParent(transform, false);
            holder.transform.localPosition = Vector3.up * 1f;
            source = holder.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 1f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = profile != null ? profile.MinDistance : 1f;
            source.maxDistance = profile != null ? profile.MaxDistance : 20f;
            source.outputAudioMixerGroup = m_AudioSource != null ? m_AudioSource.outputAudioMixerGroup : null;
            return source;
        }

        public void CustomUpdate()
        {
            if (m_Blackboard == null || !isActiveAndEnabled)
            {
                return;
            }

            float deltaTime = Time.deltaTime;

            if (m_Blackboard.PlayerTransform == null)
            {
                m_Blackboard.PlayerTransform = m_PlayerLocator?.PlayerTransform;
            }

            UpdatePerception(deltaTime);

            if (m_Blackboard.AttackCooldownTimer > 0f)
            {
                m_Blackboard.AttackCooldownTimer -= deltaTime;
            }

            m_AngerMeter?.Tick(m_Blackboard.CanSeePlayer, m_Blackboard.ZoneInfectionLevel, deltaTime);

            // В проёме бота ведёт анимация прохода, на связи перелезания - анимация перелезания, на обычной связи
            // (m_WalkNavMeshLinks) - он идёт сам; состояние поведения ждёт. С галочкой "Хватать сразу" игрок рядом и
            // между ними пусто - проход не начинается (начатый кончается там, где бот стоит), погоня сразу нападает.
            // Посреди перелезания так нападает любой бот: расстояние и луч - от тела, а не от начала связи.
            if (m_Climb.IsActive && m_StateMachine.CurrentStateId == NpcStateId.Chase && NpcChaseState.CanAttack(m_Blackboard))
            {
                GrabFromClimb(deltaTime);
            }
            else if (m_GrabAtOnce && CanGrabRightAway())
            {
                FinishPassesToGrab();
                m_StateMachine.Tick(deltaTime);
            }
            else if (m_Doorway.IsActive || m_UseDoorwayAnimations && m_Doorway.TryStart(m_Blackboard, CurrentAnimations, m_AnimatorDriver))
            {
                m_Doorway.Tick(m_Blackboard, deltaTime);
            }
            else if (m_Climb.IsActive || m_Climb.TryStart(m_Blackboard, CurrentAnimations as INpcClimbAnimations, m_AnimatorDriver))
            {
                m_Climb.Tick(m_Blackboard, m_AnimatorDriver, deltaTime);
            }
            else if (m_LinkWalk.IsActive || m_WalkNavMeshLinks && m_LinkWalk.TryStart(m_Blackboard))
            {
                m_LinkWalk.Tick(m_Blackboard, deltaTime);
            }
            else
            {
                m_StateMachine.Tick(deltaTime);
            }

            UpdateLookAround(deltaTime);

            if (m_FaceMoveDirection)
            {
                FaceMoveDirection(deltaTime);
            }

            m_CurrentSpeed = 0f;

            // In a doorway the bot is moved by the doorway clip, not by the agent: no speed for the animator (steps: FootstepSpeed).
            if (NpcNavigation.IsReady(m_Agent) && !m_Doorway.IsActive)
            {
                var velocity = m_Agent.velocity;
                velocity.y = 0f;
                m_CurrentSpeed = velocity.magnitude;
            }

            // Перед перелезанием агент стоит, бот сам доходит до начала связи: скорость для аниматора - его.
            if (m_Climb.IsActive)
            {
                m_CurrentSpeed = m_Climb.MoveSpeed;
            }
            else if (m_LinkWalk.IsMoving)
            {
                m_CurrentSpeed = m_LinkWalk.MoveSpeed;
            }
            else
            {
                m_CurrentSpeed = m_Climb.SpeedAfterClimb(m_Agent, m_CurrentSpeed, deltaTime);
            }

            m_AnimatorDriver.Update(m_CurrentSpeed, m_StateMachine.CurrentStateId, m_Blackboard.IsAggressive, Anger);
            m_Audio.Tick(transform.position, FootstepSpeed, deltaTime);
            UpdatePose(deltaTime);
            UpdateHeadLook();
        }

        /// <summary>
        /// Встать точно в точку (поза вне NavMesh: в ванне, на стуле, вплотную к раковине) - плавно, за PoseBlendSeconds.
        /// Агент остаётся на ближайшем месте NavMesh и модель не двигает, пока поза не снята (<see cref="ClearPose"/>).
        /// </summary>
        public void SetPose(Transform point)
        {
            if (point == null)
            {
                return;
            }

            SetPose(point.position, Quaternion.Euler(0f, point.eulerAngles.y, 0f), PoseBlendSeconds);
        }

        private void SetPose(Vector3 position, Quaternion rotation, float blendSeconds)
        {
            if (m_Agent != null)
            {
                m_Agent.updatePosition = false;
                m_Agent.updateRotation = false;
            }

            m_IsPosed = true;
            m_IsPoseReturning = false;
            m_PoseFromPosition = transform.position;
            m_PoseFromRotation = transform.rotation;
            m_PoseToPosition = position;
            m_PoseToRotation = rotation;
            m_PoseBlendSeconds = blendSeconds;
            m_PoseBlend = 0f;

            // Без перехода - бот сразу стоит в точке.
            if (blendSeconds <= 0f)
            {
                transform.SetPositionAndRotation(position, rotation);
                m_PoseBlend = 1f;
            }
        }

        /// <summary>
        /// Снять позу: модель плавно возвращается на ближайшее место NavMesh, потом агент снова её водит.
        /// </summary>
        public void ClearPose()
        {
            if (!m_IsPosed || m_IsPoseReturning)
            {
                return;
            }

            // Агент всё это время стоял на ближайшем к точке месте NavMesh (а не за стеной) - туда и возвращаемся.
            var target = transform.position;

            if (m_Agent != null && NpcNavigation.IsReady(m_Agent))
            {
                target = m_Agent.nextPosition;
            }
            else if (NavMesh.SamplePosition(transform.position, out var hit, 2f, NavMesh.AllAreas))
            {
                target = hit.position;
            }

            m_IsPoseReturning = true;
            m_PoseFromPosition = transform.position;
            m_PoseFromRotation = transform.rotation;
            m_PoseToPosition = target;
            m_PoseToRotation = transform.rotation;
            m_PoseBlendSeconds = PoseBlendSeconds;
            m_PoseBlend = 0f;
        }

        /// <summary>
        /// Лицом по ходу: тело поворачивается к скорости агента не быстрее его Angular Speed.
        /// В позе и в проёме бота ведут они сами.
        /// </summary>
        private void FaceMoveDirection(float deltaTime)
        {
            if (!NpcNavigation.IsReady(m_Agent) || m_IsPosed || m_Doorway.IsActive || m_Climb.IsActive)
            {
                return;
            }

            m_Agent.updateRotation = false;
            var velocity = m_Agent.velocity;
            velocity.y = 0f;

            if (velocity.sqrMagnitude < FaceMinSpeed * FaceMinSpeed)
            {
                return;
            }

            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(velocity),
                m_Agent.angularSpeed * deltaTime);
        }

        private void UpdatePose(float deltaTime)
        {
            if (!m_IsPosed || m_PoseBlend >= 1f && !m_IsPoseReturning)
            {
                return;
            }

            m_PoseBlend = Mathf.Min(1f, m_PoseBlend + deltaTime / Mathf.Max(0.01f, m_PoseBlendSeconds));
            float t = Mathf.SmoothStep(0f, 1f, m_PoseBlend);
            transform.SetPositionAndRotation(Vector3.Lerp(m_PoseFromPosition, m_PoseToPosition, t),
                Quaternion.Slerp(m_PoseFromRotation, m_PoseToRotation, t));

            if (!m_IsPoseReturning || m_PoseBlend < 1f)
            {
                return;
            }

            m_IsPosed = false;
            m_IsPoseReturning = false;

            if (m_Agent != null)
            {
                // Warp drops the agent's path: the bot may already have a new goal (MoveTo, search point) - keep it.
                bool hadPath = m_Agent.isOnNavMesh && (m_Agent.hasPath || m_Agent.pathPending);
                var destination = m_Agent.destination;

                if (m_Agent.isOnNavMesh || NavMesh.SamplePosition(m_PoseToPosition, out _, 0.5f, m_Agent.areaMask))
                {
                    m_Agent.Warp(m_PoseToPosition);
                }

                m_Agent.updatePosition = true;
                m_Agent.updateRotation = true;

                if (hadPath && m_Agent.isOnNavMesh)
                {
                    m_Agent.SetDestination(destination);
                }
            }
        }

        /// <summary>
        /// Голова к игроку (MonsterHeadLook на модели), когда бот видит игрока и злость не ниже порога типа, а также
        /// при шипении и рыке. Только для режима "Шкала злости" - у остальных ботов голову не трогаем.
        /// </summary>
        private void UpdateHeadLook()
        {
            if (m_HeadLook == null || m_AngerMeter == null)
            {
                return;
            }

            var state = m_StateMachine.CurrentStateId;
            bool look = !m_IsKilling && (m_Blackboard.CanSeePlayer && Anger >= m_Definition.HeadLookAngerThreshold ||
                                         state == NpcStateId.Threaten || state == NpcStateId.Roar);
            m_HeadLook.Weight = look ? 1f : 0f;
        }

        /// <summary>
        /// Между грудью бота и игроком нет препятствий: луч от груди бота до середины тела игрока не задевает
        /// коллайдеры окружения (свои коллайдеры бота и тело игрока не в счёт).
        /// </summary>
        public bool HasClearLineToPlayer()
        {
            var player = m_Blackboard?.PlayerTransform;

            if (player == null)
            {
                return false;
            }

            if (m_LinePlayer != player)
            {
                m_LinePlayer = player;
                m_LinePlayerBody = player.GetComponent<CharacterController>();
            }

            Vector3 target = m_LinePlayerBody != null && m_LinePlayerBody.enabled
                ? m_LinePlayerBody.bounds.center
                : player.position + Vector3.up;
            Vector3 chest = BodyPosition + Vector3.up * ((m_Agent != null ? m_Agent.height : 1.8f) * ChestHeightFraction);
            Vector3 toTarget = target - chest;
            float length = toTarget.magnitude;

            if (length < 0.01f)
            {
                return true;
            }

            int count = Physics.RaycastNonAlloc(chest, toTarget / length, s_LineHits, length, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);

            for (int i = 0; i < count; i++)
            {
                var hitTransform = s_LineHits[i].transform;

                if (hitTransform.IsChildOf(transform) || hitTransform == player || hitTransform.IsChildOf(player))
                {
                    continue;
                }

                return false;
            }

            return true;
        }

        // Галочка "Хватать сразу": бот в погоне, знает, где игрок, и может напасть (в досягаемости, по высоте, луч чист).
        private bool CanGrabRightAway()
        {
            return m_StateMachine.CurrentStateId == NpcStateId.Chase
                   && (m_Blackboard.IsHunting || m_Blackboard.CanSeePlayer)
                   && NpcChaseState.CanAttack(m_Blackboard);
        }

        private void FinishPassesToGrab()
        {
            if (!m_Doorway.IsActive && !m_Climb.IsActive && !m_LinkWalk.IsActive)
            {
                return;
            }

            LogDebug("игрок рядом - проход прерван, хватает");
            m_Doorway.Finish(m_Blackboard);
            m_Climb.Finish(m_Blackboard);
            m_LinkWalk.Finish(m_Blackboard);
        }

        // Игрок рядом с телом посреди перелезания: оно кончается там, где тело, и бот сразу нападает. NavMesh там нет - на время
        // атаки бот стоит в позе; атака кончилась (удар, промах) - поза снимается, и он возвращается к агенту, на ближний
        // конец связи.
        private void GrabFromClimb(float deltaTime)
        {
            m_IsGrabbingOnSlope = m_Climb.IsToOtherFloor;
            m_Climb.FinishAtBody(m_Blackboard, m_AnimatorDriver);
            ChangeState(NpcStateId.Attack);
            SetPose(transform.position, transform.rotation, 0f);
            // Убийство - в этом же кадре: иначе кадр бот стоял бы у игрока в позе после перелезания.
            m_StateMachine.Tick(deltaTime);
            m_IsGrabbingOnSlope = false;
        }

        private void UpdatePerception(float deltaTime)
        {
            var player = m_Blackboard.PlayerTransform;

            if (player == null)
            {
                m_Blackboard.CanSeePlayer = false;
                m_Blackboard.DistanceToPlayer = float.MaxValue;
                return;
            }

            bool canSee = m_Perception.CanSee(player, out float distance);
            m_Blackboard.DistanceToPlayer = m_Climb.IsActive ? Vector3.Distance(BodyPosition, player.position) : distance;

            if (canSee && !m_Blackboard.CanSeePlayer)
            {
                LogDebug("видит игрока");
            }
            else if (!canSee && m_Blackboard.CanSeePlayer)
            {
                LogDebug("потерял игрока из виду");
            }

            m_Blackboard.CanSeePlayer = canSee;

            if (canSee)
            {
                m_Blackboard.LastKnownPlayerPosition = player.position;
                m_Blackboard.HasLastKnownPlayerPosition = true;
                m_Blackboard.TimeSincePlayerLastSeen = 0f;
            }
            else
            {
                m_Blackboard.TimeSincePlayerLastSeen += deltaTime;
            }
        }

        private void OnStateChanged(NpcStateId from, NpcStateId to)
        {
            if (from != to)
            {
                LogDebug($"{from} -> {to}");
            }

            // Поза на точке остаётся только пока бот занят своими делами, шипит, рычит или тянет руки (не вставая).
            if (to != NpcStateId.Patrol && to != NpcStateId.Threaten && to != NpcStateId.Roar && to != NpcStateId.Reach)
            {
                ClearPose();
            }

            // Команда пришла, пока бот проходил проём или перелезал: проход заканчивается сразу, там, где он стоит.
            if (from != to)
            {
                m_Doorway.Finish(m_Blackboard);
                m_Climb.Finish(m_Blackboard);
            }

            // Связь перелезания "обратно только спокойным" - спокойному снова открыта.
            if (to == m_Blackboard.CalmState)
            {
                m_Climb.OpenWayBack(m_Blackboard);
            }

            // Анимация убийства идёт, пока бот в действии (Perform); другая команда её заканчивает.
            if (m_IsKilling && from == NpcStateId.Perform && to != NpcStateId.Perform)
            {
                SetKilling(false);
            }

            m_Audio?.OnStateChanged(to);
            StateChanged?.Invoke(from, to);
        }

        private void OnFormChanged(NpcAppearance.Form form)
        {
            BindForm();
            LogDebug($"облик '{form?.Key}'");
        }

        private void BindForm()
        {
            var formAnimator = m_Appearance != null ? m_Appearance.Current?.Animator : null;
            var animator = formAnimator != null ? formAnimator : m_Animator;
            var animations = CurrentAnimations;
            m_AnimatorDriver.Bind(animator);
            m_AnimatorDriver.SetRunClipSpeed(animations is INpcRunAnimationSpeed run ? run.RunClipSpeed : 0f);
            m_AnimatorDriver.SetTransitionClips(animations is INpcTransitionAnimations transitions ? transitions.TransitionClips : null);
            m_Climb.Bind(m_Agent, animations as INpcClimbAnimations);
            m_HeadLook = animator != null ? animator.GetComponentInChildren<MonsterHeadLook>(true) : null;
            m_ReachAim = animator != null ? animator.GetComponentInChildren<MonsterReachAim>(true) : null;
            m_Audio?.SetProfile(CurrentSounds);

            if (m_StateMachine != null)
            {
                m_Audio?.OnStateChanged(m_StateMachine.CurrentStateId);
            }
        }

        // ---------------------------------------------------------------
        // Публичное API для сюжета/триггеров (UnityEvent-совместимые, без аргументов).
        // ---------------------------------------------------------------

        public void ForceIdle() => ForceState(NpcStateId.Idle);
        public void ForceObserve() => ForceState(NpcStateId.Observe);
        public void ForcePanic() => ForceState(NpcStateId.Panic);
        public void ForceWander() => ForceState(NpcStateId.Wander);

        /// <summary>Спокойный обход текущего маршрута с первой точки.</summary>
        public void ForcePatrol()
        {
            if (IsCommandLocked(nameof(ForcePatrol)))
            {
                return;
            }

            StopHunting();
            ChangeState(NpcStateId.Patrol);
        }

        /// <summary>Погоня по обычным правилам: потеряет игрока из виду - будет искать.</summary>
        public void ForceChase()
        {
            ForceState(NpcStateId.Chase);
        }

        /// <summary>
        /// Сюжетная погоня: бот всегда знает, где игрок, не ищет его и сам не останавливается -
        /// пока сюжет не вызовет LoseInterest / ForcePatrol / ForceIdle / Despawn.
        /// Чтобы погоню не снимал и возврат к спокойному поведению (после рыка, удара) - <see cref="SetRelentless"/>.
        /// </summary>
        public void ForceHunt()
        {
            if (m_Blackboard == null || IsCommandLocked(nameof(ForceHunt)))
            {
                return;
            }

            m_Blackboard.IsHunting = true;
            ChangeState(NpcStateId.Chase);
        }

        /// <summary>
        /// Погоня, которая не сбрасывается (шаг графа "NPC/Set Relentless"). Включена: бот в сюжетной погоне (всегда знает,
        /// где игрок), возврат к спокойному поведению (действие со следующим состоянием "спокойное", удар, поиск) её не
        /// снимает. Состояние бота команда не меняет: бежать за игроком велит ForceHunt (в графе - "NPC/Set State", сюжетная
        /// погоня).
        /// Выключается этой же командой, LoseInterest, ForcePatrol и Despawn. В сейв не пишется: после загрузки её снова
        /// ставит граф бота.
        /// </summary>
        public void SetRelentless(bool isRelentless)
        {
            if (m_Blackboard == null || IsCommandLocked(nameof(SetRelentless)))
            {
                return;
            }

            m_Blackboard.IsRelentless = isRelentless;

            if (isRelentless)
            {
                m_Blackboard.IsHunting = true;
            }

            LogDebug(isRelentless ? "погоня не сбрасывается" : "погоня снова сбрасывается");
        }

        public void SetRelentlessOn() => SetRelentless(true);
        public void SetRelentlessOff() => SetRelentless(false);

        /// <summary>Искать игрока вокруг места, где бот видел его последним (или вокруг себя).</summary>
        public void ForceSearch()
        {
            if (m_Blackboard == null || IsCommandLocked(nameof(ForceSearch)))
            {
                return;
            }

            m_Blackboard.SearchCenter = m_Blackboard.HasLastKnownPlayerPosition
                ? m_Blackboard.LastKnownPlayerPosition
                : transform.position;
            ChangeState(NpcStateId.Search);
        }

        /// <summary>
        /// Потерять интерес к игроку: снять сюжетную погоню, успокоиться (шкала злости сбрасывается)
        /// и вернуться к спокойному поведению.
        /// </summary>
        public void LoseInterest()
        {
            if (IsCommandLocked(nameof(LoseInterest)))
            {
                return;
            }

            StopHunting();
            PrepareReturnToCalm();
            ChangeState(m_Blackboard?.CalmState ?? m_CalmState);
        }

        /// <summary>Убрать бота со сцены (выключить объект). Погоня, которая не сбрасывается, на этом кончается.</summary>
        public void Despawn()
        {
            if (IsCommandLocked(nameof(Despawn)))
            {
                return;
            }

            if (m_Blackboard != null)
            {
                m_Blackboard.IsRelentless = false;
            }

            LogDebug("исчез");
            gameObject.SetActive(false);
        }

        /// <summary>
        /// Переключить агрессивность бота. Работает в режимах "Ручное переключение" и "Шкала злости"
        /// (там - разозлить сразу или успокоить).
        /// </summary>
        public void SetAggressive(bool value)
        {
            if (IsCommandLocked(nameof(SetAggressive)))
            {
                return;
            }

            if (m_ManualAggressionSource != null)
            {
                m_ManualAggressionSource.SetAggressive(value);
                return;
            }

            if (m_AngerMeter != null)
            {
                if (value)
                {
                    m_AngerMeter.Enrage();
                }
                else
                {
                    m_AngerMeter.CalmDown(false);
                }

                return;
            }

            Debug.LogWarning($"{nameof(NpcController)} on '{name}': SetAggressive вызван, но AggressionMode не Manual и не AngerMeter.", this);
        }

        public void SetAggressiveOn() => SetAggressive(true);
        public void SetAggressiveOff() => SetAggressive(false);

        /// <summary>
        /// Изменить шкалу злости (режим "Шкала злости"): больше нуля - злит, меньше - успокаивает.
        /// Для UnityEvent на предметах, с которыми взаимодействует игрок.
        /// </summary>
        public void AddAnger(float delta)
        {
            if (IsCommandLocked(nameof(AddAnger)))
            {
                return;
            }

            if (m_AngerMeter == null)
            {
                Debug.LogWarning($"{nameof(NpcController)} on '{name}': AddAnger вызван, но AggressionMode не 'Шкала злости'.", this);
                return;
            }

            m_AngerMeter.AddAnger(delta);
        }

        /// <summary>
        /// Подменить маршрут патрулирования целиком (сюжет может выбрать другой
        /// NpcPatrolRoute как статический параметр UnityEvent в инспекторе).
        /// </summary>
        public void SetPatrolRoute(NpcPatrolRoute newRoute)
        {
            if (IsCommandLocked(nameof(SetPatrolRoute)))
            {
                return;
            }

            m_PatrolRoute = newRoute;

            if (m_Blackboard != null)
            {
                m_Blackboard.PatrolRoute = newRoute;
                m_Blackboard.CurrentPatrolIndex = 0;
            }
        }

        /// <summary>Сменить спокойное поведение (например мимик раскрылся - теперь спокойно он бродит, а не изображает роль).</summary>
        public void SetCalmState(NpcStateId calmState)
        {
            if (IsCommandLocked(nameof(SetCalmState)))
            {
                return;
            }

            m_CalmState = calmState;

            if (m_Blackboard != null)
            {
                m_Blackboard.CalmState = calmState;
            }
        }

        /// <summary>Идти в точку (UnityEvent): спокойно, встать как повёрнута точка.</summary>
        public void MoveTo(Transform point)
        {
            if (point != null)
            {
                MoveTo(point.position, point.rotation, NpcPace.Calm, point.name);
            }
        }

        /// <summary>
        /// Идти в точку с заданной скоростью; rotation - как встать по прибытии (null - как пришёл).
        /// pointKey попадает в LastArrivedPointKey (по нему граф понимает, куда бот дошёл).
        /// isExact - встать точно в точку (до 2 см), а не в Stopping Distance агента от неё.
        /// </summary>
        public void MoveTo(Vector3 position, Quaternion? rotation, NpcPace pace, string pointKey = null, bool isExact = false)
        {
            if (m_Blackboard == null || IsCommandLocked(nameof(MoveTo)))
            {
                return;
            }

            m_Blackboard.MoveTarget = position;
            m_Blackboard.MoveTargetRotation = rotation;
            m_Blackboard.MovePace = pace;
            m_Blackboard.MoveTargetKey = pointKey;
            m_Blackboard.IsMoveExact = isExact;
            ChangeState(NpcStateId.MoveTo);
        }

        /// <summary>
        /// Мгновенно переставить бота в точку (NavMeshAgent.Warp) и повернуть, как задано (по горизонтали).
        /// Поза и проход проёма снимаются, текущее состояние начинается заново уже с нового места.
        /// </summary>
        public void Teleport(Vector3 position, Quaternion rotation)
        {
            if (IsCommandLocked(nameof(Teleport)))
            {
                return;
            }

            if (m_Blackboard != null)
            {
                m_Doorway.Finish(m_Blackboard);
                m_Climb.Finish(m_Blackboard);
            }

            m_IsPosed = false;
            m_IsPoseReturning = false;

            if (m_Agent != null && m_Agent.isActiveAndEnabled)
            {
                m_Agent.updatePosition = true;
                m_Agent.updateRotation = true;
                m_Agent.Warp(position);
            }
            else
            {
                transform.position = position;
            }

            transform.rotation = Quaternion.Euler(0f, rotation.eulerAngles.y, 0f);
            m_StateMachine?.Reenter();
            LogDebug($"перенесён в точку {position}");
        }

        /// <summary>
        /// Действие на месте по ключу анимации/звука: duration секунд, потом состояние nextState
        /// (duration 0 - стоит с этим действием до следующей команды).
        /// </summary>
        public void PlayAction(string key, float duration, NpcStateId nextState = NpcStateId.Idle)
        {
            if (m_Blackboard == null || IsCommandLocked($"{nameof(PlayAction)} '{key}'"))
            {
                return;
            }

            ActionSerial++;
            m_Blackboard.PerformKey = key;
            m_Blackboard.PerformDuration = duration;
            m_Blackboard.PerformNextState = nextState;
            ChangeState(NpcStateId.Perform);
        }

        /// <summary>
        /// Охрана: бот стоит на месте и раз в случайную паузу (от pauseMin до pauseMax секунд, от конца действия до начала
        /// следующего) делает действие actionKey на actionDuration секунд - пока не придёт другая команда. Первое действие -
        /// через firstPause секунд от команды (0 - сразу). Ключ пуст - просто стоит.
        /// Бот уже в охране - она не начинается заново: начатое действие доигрывает, анимация не перезапускается, следующее
        /// действие - уже по новой команде, не раньше firstPause от неё.
        /// Действия охраны не считаются в ActionSerial - условие графа "NPC/Action Finished" их не ждёт.
        /// </summary>
        public void StandGuard(string actionKey, float actionDuration, float pauseMin, float pauseMax, float firstPause)
        {
            if (m_Blackboard == null || IsCommandLocked($"{nameof(StandGuard)} '{actionKey}'"))
            {
                return;
            }

            m_Blackboard.GuardActionKey = actionKey;
            m_Blackboard.GuardActionDuration = actionDuration;
            m_Blackboard.GuardPauseMin = pauseMin;
            m_Blackboard.GuardPauseMax = pauseMax;
            m_Blackboard.GuardNextActionIn = firstPause;

            if (CurrentState != NpcStateId.Guard)
            {
                ChangeState(NpcStateId.Guard);
            }
        }

        /// <summary>
        /// Осмотреться: seconds секунд стоит с действием actionKey (обычно 'Idle') и поворачивается корпусом влево-вправо
        /// на angle градусов (туда и обратно за period секунд), потом состояние nextState.
        /// </summary>
        public void LookAround(float seconds, float angle, float period, string actionKey, NpcStateId nextState = NpcStateId.Idle)
        {
            if (m_Blackboard == null || IsCommandLocked(nameof(LookAround)))
            {
                return;
            }

            PlayAction(actionKey, seconds, nextState);
            m_LookAroundSerial = ActionSerial;
            m_LookAroundRotation = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
            m_LookAroundAngle = angle;
            m_LookAroundPeriod = Mathf.Max(0.5f, period);
            m_LookAroundTime = 0f;
            LogDebug($"осматривается {seconds:0.#} с");
        }

        private void UpdateLookAround(float deltaTime)
        {
            if (m_LookAroundSerial == 0)
            {
                return;
            }

            // Осмотр кончился или его перебила другая команда.
            if (ActionSerial != m_LookAroundSerial || CurrentState != NpcStateId.Perform)
            {
                m_LookAroundSerial = 0;
                return;
            }

            m_LookAroundTime += deltaTime;
            float yaw = m_LookAroundAngle * Mathf.Sin(m_LookAroundTime * 2f * Mathf.PI / m_LookAroundPeriod);
            transform.rotation = m_LookAroundRotation * Quaternion.Euler(0f, yaw, 0f);
        }

        /// <summary>
        /// Выбить дверь с разбега (анимация профиля "Выбить дверь с разбега"): бот сразу стоит на расстоянии разбега перед
        /// дверью лицом к ней, анимация идёт с первого кадра, в момент удара дверь вылетает (IBreakableDoor.Break). В конце
        /// бот стоит там, где его оставила анимация, и ждёт команды (Idle); в графе - условие "NPC/Action Finished".
        /// Дверь уже выбита (удар был, а конец анимации перебила другая команда) - анимации нет, действие сразу закончено.
        /// door - дверь или её проём: IBreakableDoor ищется в нём и его детях, потом в родителях.
        /// </summary>
        public bool BreakDoor(Transform door)
        {
            if (m_Blackboard == null || door == null || IsCommandLocked(nameof(BreakDoor)))
            {
                return false;
            }

            var clip = CurrentAnimations is INpcDoorBreakAnimation animations ? animations.DoorBreak : default;

            if (!clip.IsSet)
            {
                Debug.LogWarning($"[NPC] {name}: в профиле нет анимации 'Выбить дверь с разбега' - дверь '{door.name}' не выбить.", this);
                return false;
            }

            var breakable = door.GetComponentInChildren<IBreakableDoor>(true) ?? door.GetComponentInParent<IBreakableDoor>(true);

            if (breakable == null)
            {
                Debug.LogWarning($"[NPC] {name}: у '{door.name}' нет выбиваемой двери (IBreakableDoor) - анимация без двери.", this);
            }
            else if (breakable.IsBroken.CurrentValue)
            {
                ActionSerial++;
                NotifyActionFinished();
                LogDebug($"дверь '{door.name}' уже выбита - не выбивает");
                return true;
            }

            var direction = door.position - transform.position;
            direction.y = 0f;
            direction = direction.sqrMagnitude > 0.0001f ? direction.normalized : transform.forward;
            var start = door.position - direction * clip.StartDistance;
            start.y = transform.position.y;
            var startRotation = Quaternion.LookRotation(direction);

            // Бот уже стоит почти в начале (дошёл до точки перед дверью): доезжает до него плавно, без скачка в первом кадре.
            float startBlend = IsNearPose(start, startRotation) ? PoseBlendSeconds : 0f;

            PlayAction(clip.AnimatorState, 0f, NpcStateId.Perform);
            SetPose(start, startRotation, startBlend);
            PlayClipFromStart(clip.AnimatorState);
            LogDebug($"выбивает дверь '{door.name}' с разбега {clip.StartDistance:0.##} м");
            BreakDoorAsync(clip, breakable, ActionSerial).Forget();
            return true;
        }

        private async UniTaskVoid BreakDoorAsync(NpcDoorBreakClip clip, IBreakableDoor door, int serial)
        {
            var timer = KillClipTimer(clip.AnimatorState);
            var token = destroyCancellationToken;
            await UniTask.WaitUntil(() => IsClipInterrupted(serial) || timer() >= clip.BreakTime, cancellationToken: token);

            if (IsClipInterrupted(serial))
            {
                return;
            }

            if (door != null && !(door is UnityEngine.Object doorObject && doorObject == null) && !door.IsBroken.CurrentValue)
            {
                door.Break();
            }

            DoorBreakCount++;
            LogDebug("дверь выбита");
            await UniTask.WaitUntil(() => IsClipInterrupted(serial) || timer() >= clip.Duration, cancellationToken: token);

            if (!IsClipInterrupted(serial))
            {
                FinishClip(clip.EndOffset, clip.ExitState);
            }
        }

        /// <summary>
        /// Бот стоит не дальше NearPoseDistance и повёрнут не больше чем на NearPoseDegrees от этой позы.
        /// </summary>
        private bool IsNearPose(Vector3 position, Quaternion rotation)
        {
            var offset = position - transform.position;
            offset.y = 0f;
            float yaw = Mathf.Abs(Mathf.DeltaAngle(transform.eulerAngles.y, rotation.eulerAngles.y));
            return offset.magnitude <= NearPoseDistance && yaw <= NearPoseDegrees;
        }

        /// <summary>
        /// Захлопнуть дверь рукой, не вставая (анимация профиля "Захлопнуть дверь рукой"; реакция сцены - UnityEvent
        /// с дверью аргументом). Бот сидит на своей точке маршрута (поза, спокойное поведение) - анимация с первого кадра
        /// (переходом) там же, где он сидит, в момент толчка (SlamTime) дверь захлопывается и запирается, в конце анимации
        /// бот снова в спокойном поведении на той же точке. Не сидит (идёт, гонится), в профиле нет этой анимации или дверь
        /// закрыта, но не заперта - дверь захлопывается сразу, бот её не трогает. Дверь уже закрыта и заперта (её состояние
        /// пришло из сохранения) - ничего не происходит: ни хлопка, ни анимации.
        /// </summary>
        public void SlamDoorShut(InteractionDoor door)
        {
            if (door == null)
            {
                return;
            }

            if (!door.IsOpen.CurrentValue && door.IsLocked.CurrentValue)
            {
                LogDebug($"дверь '{door.name}' уже закрыта и заперта - не захлопывает");
                return;
            }

            var clip = CurrentAnimations is INpcDoorSlamAnimation animations ? animations.DoorSlam : default;
            bool isSeated = m_Blackboard != null && CurrentState == NpcStateId.Patrol && m_IsPosed && !m_IsPoseReturning;

            if (!isSeated || !clip.IsSet || !door.IsOpen.CurrentValue ||
                IsCommandLocked(nameof(SlamDoorShut)))
            {
                door.SlamShutAndLock();
                LogDebug($"дверь '{door.name}' захлопнута сразу");
                return;
            }

            var position = transform.position;
            var rotation = transform.rotation;

            // Анимация - с первого кадра, переходом из той, что сейчас (он ест или пьёт, руки где угодно), как у других
            // действий: без рывка рук и головы. Корень и место те же - сидит.
            PlayAction(clip.AnimatorState, 0f, NpcStateId.Perform);
            SetPose(position, rotation, 0f);
            LogDebug($"тянется захлопнуть дверь '{door.name}'");
            SlamDoorAsync(clip, door, ActionSerial).Forget();
        }

        private async UniTaskVoid SlamDoorAsync(NpcDoorSlamClip clip, InteractionDoor door, int serial)
        {
            var timer = KillClipTimer(clip.AnimatorState);
            var token = destroyCancellationToken;
            await UniTask.WaitUntil(() => IsClipInterrupted(serial) || timer() >= clip.SlamTime, cancellationToken: token);

            // Дверь захлопывается и тогда, когда анимацию перебили: сюжет ждёт закрытую дверь.
            if (door != null)
            {
                door.SlamShutAndLock();
            }

            LogDebug("дверь захлопнута");

            if (IsClipInterrupted(serial))
            {
                return;
            }

            await UniTask.WaitUntil(() => IsClipInterrupted(serial) || timer() >= clip.Duration, cancellationToken: token);

            if (IsClipInterrupted(serial))
            {
                return;
            }

            // Анимация кончилась в позе, с которой началась: бот снова занят своими делами на ближайшей точке маршрута,
            // злость не сбрасывается.
            NotifyActionFinished();
            m_Blackboard.PatrolResumeNearest = true;
            ChangeState(m_Blackboard.CalmState);
        }

        /// <summary>
        /// Схватить игрока и бросить (анимация профиля "Схватить и бросить игрока"), анимация с первого кадра. В момент
        /// броска игрока отпускают, дальше он летит сам (IPlayerThrow) - это не смерть. В конце бот стоит и ждёт команды
        /// (Idle); в графе - условие "NPC/Action Finished".
        /// throwPoint не задан - как убийство от первого лица: бот сразу стоит перед игроком лицом к нему, камера игрока
        /// сразу в кости глаз игрока.
        /// throwPoint задан - бот хватает игрока с места, без переноса. Точка задаёт только направление броска (её синяя
        /// ось) и полосу, на которую бот, если нужно, шагает. Бот сразу поворачивается по направлению броска (в начале
        /// анимации тело стоит к игроку спиной и само разворачивается, поэтому поворот опоры не виден) и в шагах
        /// разворота делает не больше одного шага (<see cref="PlanGrabStep"/>). Вид и тело игрока плавно переезжают от
        /// того места, где он стоял, к месту игрока в анимации (кость глаз в кадре 0) и приходят туда к GrabTime, когда
        /// руки берут его. Пока бот шагает, держит и бросает, его коллайдеры не толкают тело игрока.
        /// </summary>
        public bool GrabAndThrowPlayer(Transform throwPoint = null)
        {
            if (m_Blackboard == null || IsCommandLocked(nameof(GrabAndThrowPlayer)))
            {
                return false;
            }

            var profile = CurrentAnimations;
            var clip = profile is INpcThrowAnimation animations ? animations.Throw : default;
            var eye = profile != null && m_Animator != null ? FindChild(m_Animator.transform, profile.KillEyeBone) : null;

            if (!clip.IsSet || eye == null || m_Blackboard.PlayerTransform == null || PlayerCapture == null || PlayerThrow == null ||
                IsPlayerCaptured)
            {
                Debug.LogWarning($"[NPC] {name}: схватить и бросить нельзя (анимация в профиле: {clip.IsSet}, кость глаз: {eye != null}, " +
                                 $"поимка: {PlayerCapture != null}, бросок игрока: {PlayerThrow != null}, игрок уже схвачен: {IsPlayerCaptured}).", this);
                return false;
            }

            PlayerCapture.Capture(transform);
            PlayAction(clip.AnimatorState, 0f, NpcStateId.Perform);
            SetKilling(true);

            if (throwPoint == null)
            {
                SnapToPlayer(clip.Distance);
                PlayClipFromStart(clip.AnimatorState);
                PlayerCapture.AttachView(eye);
                LogDebug($"схватил игрока '{clip.AnimatorState}'");
                ThrowAsync(clip, eye, Vector3.zero, ActionSerial).Forget();
                return true;
            }

            // С места: опора сразу по направлению броска, положение - прежнее (шаг - позже, в шагах разворота).
            SetPose(transform.position, Quaternion.Euler(0f, throwPoint.eulerAngles.y, 0f), 0f);
            PlayClipFromStart(clip.AnimatorState);
            var step = PlanGrabStep(clip, eye, throwPoint, out string stepReport);
            SetPlayerCollisionIgnored(true);
            PlayerCapture.AttachView(eye, clip.GrabTime);
            LogDebug($"схватил игрока '{clip.AnimatorState}' с места, бросает по точке '{throwPoint.name}': {stepReport}");
            ThrowAsync(clip, eye, step, ActionSerial).Forget();
            return true;
        }

        /// <summary>
        /// Единственный шаг бота, когда он хватает игрока с места (м, в мире; ноль - не шагает). Не длиннее
        /// clip.StepLength и не уходит с NavMesh:
        ///  - вбок, на полосу броска (линия через throwPoint по её направлению) - только если бросок с места упрётся в стену
        ///    или мебель (<see cref="HasRoomForThrow"/>);
        ///  - вперёд, к игроку - только если иначе игрока пришлось бы подтягивать дальше clip.StepFromDistance; на сколько
        ///    хватит остатка шага.
        /// Анимация уже стоит в кадре 0 (по кости глаз - где игрок в анимации).
        /// </summary>
        private Vector3 PlanGrabStep(NpcThrowClip clip, Transform eye, Transform throwPoint, out string report)
        {
            var position = transform.position;
            var rotation = transform.rotation;
            var forward = rotation * Vector3.forward;
            var eyeOffset = Quaternion.Inverse(rotation) * (eye.position - position);
            var step = Vector3.zero;

            bool hasRoom = HasRoomForThrow(position, rotation, clip, eyeOffset.y, out float free);
            report = hasRoom ? "бросок с места свободен" : $"бросок с места упрётся через {free:F2} м";

            if (clip.StepLength <= 0f)
            {
                report += ", шаг выключен (StepLength 0)";
                return step;
            }

            if (!hasRoom)
            {
                var lane = throwPoint.position + forward * Vector3.Dot(position - throwPoint.position, forward);
                var side = lane - position;
                side.y = 0f;
                step = Vector3.ClampMagnitude(side, clip.StepLength);
            }

            var player = m_Blackboard.PlayerTransform;
            var pull = player.position - (position + step + rotation * eyeOffset);
            pull.y = 0f;
            float along = Vector3.Dot(pull, forward);

            if (pull.magnitude > clip.StepFromDistance && along > 0f)
            {
                float rest = Mathf.Sqrt(Mathf.Max(0f, clip.StepLength * clip.StepLength - step.sqrMagnitude));
                step += forward * Mathf.Min(along, rest);
            }

            if (step.sqrMagnitude > 0.0001f && m_Agent != null)
            {
                var filter = new NavMeshQueryFilter { agentTypeID = m_Agent.agentTypeID, areaMask = m_Agent.areaMask };

                if (NavMesh.SamplePosition(position, out var from, 0.5f, filter) &&
                    NavMesh.Raycast(from.position, from.position + step, out var hit, filter))
                {
                    step = hit.position - from.position;
                    report += ", шаг укорочен краем NavMesh";
                }
            }

            step.y = 0f;
            pull = player.position - (position + step + rotation * eyeOffset);
            pull.y = 0f;
            report += $", шаг {step.magnitude:F2} м, игрока подтягивает на {pull.magnitude:F2} м";
            return step;
        }

        /// <summary>
        /// Хватит ли места броску из этой позиции: тело игрока (капсула радиуса его CharacterController от пола до глаз,
        /// eyeHeight - высота глаз игрока в анимации) от места, где его отпускают (clip.ReleaseEye), летит по направлению
        /// броска столько, сколько длится полёт до пола (по ReleaseEye, ReleaseVelocity и тяготению). Мешает любая стена или
        /// мебель, кроме самого бота и игрока. free - сколько метров по полу свободно.
        /// </summary>
        private bool HasRoomForThrow(Vector3 position, Quaternion rotation, NpcThrowClip clip, float eyeHeight, out float free)
        {
            var player = m_Blackboard.PlayerTransform;
            var body = player.GetComponent<CharacterController>();
            float radius = body != null ? body.radius : KillSpaceRadius;
            float gravity = Physics.gravity.y < -0.01f ? -Physics.gravity.y : 9.81f;
            float feet = Mathf.Max(0f, clip.ReleaseEye.y - eyeHeight);
            float lift = clip.ReleaseVelocity.y;
            float time = (lift + Mathf.Sqrt(lift * lift + 2f * gravity * feet)) / gravity;
            var velocity = rotation * clip.ReleaseVelocity;
            velocity.y = 0f;
            float length = velocity.magnitude * time;
            free = length;

            if (length <= 0.01f)
            {
                return true;
            }

            var start = position + rotation * new Vector3(clip.ReleaseEye.x, 0f, clip.ReleaseEye.z);
            var bottom = start + Vector3.up * (radius + ThrowFloorClearance);
            var top = start + Vector3.up * Mathf.Max(radius + ThrowFloorClearance, eyeHeight);
            var hits = Physics.CapsuleCastAll(bottom, top, radius, velocity.normalized, length, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);
            bool hasRoom = true;

            foreach (var hit in hits)
            {
                if (hit.collider.transform.IsChildOf(transform) || hit.collider.transform.IsChildOf(player))
                {
                    continue;
                }

                hasRoom = false;
                free = Mathf.Min(free, hit.distance);
            }

            return hasRoom;
        }

        /// <summary>
        /// Коллайдеры бота и тело игрока (CharacterController) не сталкиваются: пока бот шагает, держит и бросает игрока,
        /// его капсула не выталкивает игрока (например, сквозь стену). Возвращается в момент броска или если бросок прервали.
        /// </summary>
        private void SetPlayerCollisionIgnored(bool isIgnored)
        {
            var player = m_Blackboard?.PlayerTransform;
            var body = player != null ? player.GetComponent<CharacterController>() : null;

            if (body == null)
            {
                return;
            }

            foreach (var own in GetComponentsInChildren<Collider>(true))
            {
                if (own != null && own != body)
                {
                    Physics.IgnoreCollision(body, own, isIgnored);
                }
            }
        }

        private async UniTaskVoid ThrowAsync(NpcThrowClip clip, Transform eye, Vector3 step, int serial)
        {
            var timer = KillClipTimer(clip.AnimatorState);
            var token = destroyCancellationToken;

            // Свой единственный шаг бот делает в шагах разворота анимации - плавно, без скачка.
            if (step.sqrMagnitude > 0f)
            {
                await UniTask.WaitUntil(() => IsClipInterrupted(serial) || timer() >= clip.StepTime.x, cancellationToken: token);

                if (!IsClipInterrupted(serial))
                {
                    SetPose(transform.position + step, transform.rotation, Mathf.Max(0.01f, clip.StepTime.y - clip.StepTime.x));
                }
            }

            await UniTask.WaitUntil(() => IsClipInterrupted(serial) || timer() >= clip.ReleaseTime, cancellationToken: token);

            if (IsClipInterrupted(serial))
            {
                // Другая команда перебила бросок - игрока отпускаем, иначе он так и остался бы без управления.
                SetKilling(false);
                SetPlayerCollisionIgnored(false);
                PlayerCapture?.Release();
                LogDebug("бросок прерван другой командой - игрок отпущен");
                return;
            }

            // Анимация есть в аниматоре - глаза игрока там, где их держит кость; нет - по данным профиля.
            var animator = m_AnimatorDriver.Animator;
            bool isClipPlaying = animator != null && animator.isActiveAndEnabled && animator.GetCurrentAnimatorStateInfo(0).IsName(clip.AnimatorState);
            var eyePosition = isClipPlaying ? eye.position : transform.position + transform.rotation * clip.ReleaseEye;
            var eyeRotation = isClipPlaying ? eye.rotation : Quaternion.LookRotation(transform.position + Vector3.up * m_Definition.EyeHeight - eyePosition);
            var velocity = transform.rotation * clip.ReleaseVelocity;

            PlayerCapture.Release();
            PlayerThrow.Throw(eyePosition, eyeRotation, velocity, transform);
            // Тело игрока уже перенесено к глазам (перед ботом) - столкновения с ним снова как обычно.
            SetPlayerCollisionIgnored(false);
            ThrowCount++;
            LogDebug($"бросил игрока: глаза {eyePosition}, скорость {velocity}" + (isClipPlaying ? string.Empty : " (по данным профиля: анимации нет в аниматоре)"));

            await UniTask.WaitUntil(() => IsClipInterrupted(serial) || timer() >= clip.Duration, cancellationToken: token);

            if (!IsClipInterrupted(serial))
            {
                FinishClip(clip.EndOffset, clip.ExitState);
            }
        }

        /// <summary>Действие с этим номером перебила другая команда (новое действие или другое состояние).</summary>
        private bool IsClipInterrupted(int serial)
        {
            return ActionSerial != serial || CurrentState != NpcStateId.Perform;
        }

        /// <summary>Анимация с первого кадра без перехода - если такое состояние есть в аниматоре.</summary>
        private void PlayClipFromStart(string animatorState)
        {
            var animator = m_AnimatorDriver.Animator;

            if (animator != null && animator.HasState(0, Animator.StringToHash(animatorState)))
            {
                PlayKillClipFromStart(animatorState);
            }
            else
            {
                Debug.LogWarning($"[NPC] {name}: в аниматоре нет состояния '{animatorState}' - бот стоит без этой анимации.", this);
            }
        }

        /// <summary>
        /// Анимация, в которой бот сам уходит вперёд (выбить дверь, бросок), кончилась: бот сразу встаёт туда, где его
        /// оставила анимация, аниматор - в exitState без перехода (иначе тело на миг уехало бы дальше), агент снова водит
        /// бота. Дальше бот стоит (Idle) и ждёт команды.
        /// </summary>
        private void FinishClip(Vector2 endOffset, string exitState)
        {
            var rotation = transform.rotation;
            var end = transform.position + rotation * new Vector3(endOffset.x, 0f, endOffset.y);

            if (m_Agent != null)
            {
                var filter = new NavMeshQueryFilter { agentTypeID = m_Agent.agentTypeID, areaMask = m_Agent.areaMask };

                if (NavMesh.SamplePosition(end, out var hit, 1f, filter))
                {
                    end = hit.position;
                }
            }

            m_IsPosed = false;
            m_IsPoseReturning = false;

            if (m_Agent != null && m_Agent.isActiveAndEnabled)
            {
                m_Agent.updatePosition = true;
                m_Agent.updateRotation = true;
                m_Agent.Warp(end);
            }

            transform.SetPositionAndRotation(end, rotation);
            NotifyActionFinished();
            ChangeState(NpcStateId.Idle);

            var animator = m_AnimatorDriver.Animator;

            if (!string.IsNullOrEmpty(exitState) && animator != null && animator.isActiveAndEnabled &&
                animator.HasState(0, Animator.StringToHash(exitState)))
            {
                animator.Play(exitState, 0, 0f);
                animator.Update(0f);
            }
        }

        /// <summary>Сменить облик (NpcAppearance) - например мимик превращается в монстра.</summary>
        public bool ChangeForm(string formKey)
        {
            if (IsCommandLocked(nameof(ChangeForm)))
            {
                return false;
            }

            if (m_Appearance == null)
            {
                Debug.LogWarning($"{nameof(NpcController)} on '{name}': у бота нет NpcAppearance - облик '{formKey}' не сменить.", this);
                return false;
            }

            return m_Appearance.SetForm(formKey);
        }

        /// <summary>Сменить облик (UnityEvent).</summary>
        public void SetForm(string formKey)
        {
            ChangeForm(formKey);
        }

        public void ForceState(NpcStateId stateId)
        {
            if (IsCommandLocked(stateId.ToString()))
            {
                return;
            }

            ChangeState(stateId);
        }

        private void ChangeState(NpcStateId stateId)
        {
            m_StateMachine?.ChangeState(stateId);
        }

        /// <summary>
        /// Бот убил игрока, и дальше загрузка сохранения: команды сюжета, графа и триггеров не выполняются - иначе бот
        /// ушёл бы посреди анимации убийства, а с ним и камера игрока (она в кости глаз игрока в его скелете).
        /// </summary>
        private bool IsCommandLocked(string command)
        {
            if (!m_IsAwaitingReload)
            {
                return false;
            }

            LogDebug($"идёт убийство - команда '{command}' не выполнена");
            return true;
        }

        private void StopHunting()
        {
            if (m_Blackboard != null)
            {
                m_Blackboard.IsHunting = false;
                m_Blackboard.IsRelentless = false;
            }
        }

        // ---------------------------------------------------------------
        // Вызывается состояниями и компонентами бота.
        // ---------------------------------------------------------------

        /// <summary>
        /// Бот возвращается к спокойному поведению: шкала злости мимика сбрасывается, обход маршрута
        /// продолжается с ближайшей точки.
        /// </summary>
        public void PrepareReturnToCalm()
        {
            if (m_Blackboard == null)
            {
                return;
            }

            // Погоня не сбрасывается - сюжетная погоня остаётся (следующая погоня бота - снова сюжетная).
            m_Blackboard.IsHunting = m_Blackboard.IsRelentless;
            m_Blackboard.PatrolResumeNearest = true;
            // Связь перелезания "обратно только спокойным" открывается до входа в спокойное состояние: его путь - уже через неё.
            m_Climb.OpenWayBack(m_Blackboard);
            m_AngerMeter?.CalmDown(m_Definition.KeepAngerAfterChase);
            LogDebug("возвращается к спокойному поведению" + (m_AngerMeter != null ? $" (злость {Anger:P0})" : string.Empty));
        }

        /// <summary>Как этот бот сейчас открывает двери (по облику, иначе по настройкам типа).</summary>
        public DoorOpenerKind GetDoorOpener(bool isChasing)
        {
            if (m_Appearance != null && m_Appearance.Current != null)
            {
                return m_Appearance.Current.DoorOpener;
            }

            return isChasing ? m_Definition.ChaseDoorOpenerKind : m_Definition.PatrolDoorOpenerKind;
        }

        /// <summary>
        /// Удар попал (вызывает состояние атаки): удар или убийство - по NpcTypeDefinitionSO.AttackKind.
        /// </summary>
        public void ApplyAttack()
        {
            if (IsCommandLocked(nameof(ApplyAttack)))
            {
                return;
            }

            if (m_Definition.AttackKind == NpcAttackKind.Kill)
            {
                RaisePlayerKilled();
            }
            else
            {
                RaisePlayerHit();
            }
        }

        /// <summary>Старое имя: засчитать удачную атаку (удар или убийство - по настройкам типа бота).</summary>
        public void CatchPlayer()
        {
            ApplyAttack();
        }

        /// <summary>
        /// Тянет руки, не вставая: верх тела (MonsterReachAim на модели, если есть) поворачивается к игроку и следит за ним;
        /// схватил или перестал - ReleaseReachAim.
        /// </summary>
        public void TrackReachAim()
        {
            if (m_ReachAim != null)
            {
                m_ReachAim.Track(transform, m_Blackboard.PlayerTransform);
            }
        }

        /// <summary>
        /// Верх тела плавно возвращается в позу анимации: за duration секунд, а если она не задана - как при захвате игрока
        /// (MonsterReachAim).
        /// </summary>
        public void ReleaseReachAim(float duration = 0f)
        {
            if (m_ReachAim == null)
            {
                return;
            }

            if (duration > 0f)
            {
                m_ReachAim.Release(duration);
            }
            else
            {
                m_ReachAim.Release();
            }
        }

        /// <summary>
        /// Игрок там, где бот достаёт его руками, не вставая (NpcTypeDefinitionSO.ReachZone, ReachHeightTolerance): перед
        /// вытянутыми руками (куда они сейчас повёрнуты), не дальше них.
        /// </summary>
        public bool IsPlayerInReach()
        {
            var player = m_Blackboard?.PlayerTransform;

            if (player == null || IsPlayerCaptured)
            {
                return false;
            }

            var offset = Quaternion.Inverse(transform.rotation) * (player.position - transform.position);

            if (m_ReachAim != null)
            {
                offset = m_ReachAim.ToReachSpace(offset);
            }

            var zone = m_Definition.ReachZone;
            return offset.z > 0f && offset.z <= zone.y && Mathf.Abs(offset.x) <= zone.x
                   && Mathf.Abs(offset.y) <= m_Definition.ReachHeightTolerance;
        }

        /// <summary>
        /// Убийство не вставая (монстр в ванне): бот остаётся в позе на месте, игрока подтягивает к нему - вид в кость глаз
        /// игрока в анимации 'Убийство не вставая' профиля, тело - под неё. Дальше - как обычное убийство.
        /// </summary>
        public void KillInReach()
        {
            if (IsCommandLocked(nameof(KillInReach)))
            {
                return;
            }

            RaisePlayerKilled(true);
        }

        /// <summary>
        /// Бот начинает удар (атака 'Удар', вызывает состояние атаки): если отмечено m_CapturePlayerOnHit - игрок схвачен,
        /// как при убийстве. true - игрок схвачен этим ударом.
        /// </summary>
        public bool TryCapturePlayerOnHit()
        {
            if (!m_CapturePlayerOnHit || m_Definition.AttackKind != NpcAttackKind.Hit || IsPlayerCaptured)
            {
                return false;
            }

            if (PlayerCapture == null)
            {
                Debug.LogWarning($"[NPC] {name}: у игрока нет PlayerCaptureController - управление перед ударом не отобрано.", this);
                return false;
            }

            PlayerCapture.Capture(transform);
            LogDebug("схватил игрока перед ударом");
            return true;
        }

        /// <summary>Бота перебили до удара - отпустить игрока, схваченного в начале удара.</summary>
        public void ReleaseCapturedPlayer()
        {
            PlayerCapture?.Release();
            LogDebug("удара не было - отпустил игрока");
        }

        private void RaisePlayerHit()
        {
            HitCount++;
            LogDebug("ударил игрока");
            PlayAnimationSound("AttackHit");
            StorySignals.Raise(m_PlayerCaughtSignal);
            StorySignals.Raise(m_PlayerHitSignal);
            m_OnPlayerHit?.Invoke();
            PlayerHit?.Invoke();
        }

        /// <param name="isSeated">Убийство не вставая (<see cref="KillInReach"/>): бот остаётся на месте, игрока подтягивает к нему.</param>
        private void RaisePlayerKilled(bool isSeated = false)
        {
            KillCount++;
            LogDebug("убил игрока");

            NpcKillClip killClip = default;
            Transform killEye = null;
            bool hasKillClip = m_CapturePlayerOnKill && PlayerCapture != null
                               && (isSeated ? TryGetReachKillClip(out killClip, out killEye) : TryGetKillClip(out killClip, out killEye));
            // Действие убийства снимает позу на точке - бот, убивающий не вставая, сразу встаёт в неё обратно.
            var seatedPosition = transform.position;
            var seatedRotation = transform.rotation;

            if (m_CapturePlayerOnKill)
            {
                if (PlayerCapture != null)
                {
                    PlayerCapture.Capture(transform);
                }
                else
                {
                    Debug.LogWarning($"[NPC] {name}: у игрока нет PlayerCaptureController - управление при поимке не отобрано.", this);
                }
            }

            StorySignals.Raise(m_PlayerCaughtSignal);
            StorySignals.Raise(m_PlayerKilledSignal);
            m_OnPlayerKilled?.Invoke();
            PlayerKilled?.Invoke();

            if (hasKillClip && isSeated)
            {
                // Не вставая: бот не двигается, анимация - плавным переходом из "тянет руки", вид игрока за
                // ReachPullDuration переезжает в его глаза в ней, тело - под них.
                PlayAction(killClip.AnimatorState, 0f, NpcStateId.Perform);
                PlayKillSound(killClip);
                SetKilling(true);
                SetPose(seatedPosition, seatedRotation, 0f);
                PlayerCapture.AttachView(killEye, m_Definition.ReachPullDuration);
                LogDebug($"убийство не вставая '{killClip.AnimatorState}'");
            }
            else if (hasKillClip)
            {
                // Убийство от первого лица, как на витрине: в этот же кадр бот стоит перед игроком лицом к нему, анимация
                // идёт с первого кадра без перехода, камера игрока - сразу в его глазах в ней.
                PlayAction(killClip.AnimatorState, 0f, NpcStateId.Perform);
                PlayKillSound(killClip);
                SetKilling(true);
                SnapToPlayer(killClip.Distance);
                PlayKillClipFromStart(killClip.AnimatorState);
                PlayerCapture.AttachView(killEye);
                LogDebug($"убийство '{killClip.AnimatorState}'");
            }

            if (hasKillClip)
            {
                if ((killClip.Darkness != null && killClip.Darkness.length > 0) || (killClip.Vignette != null && killClip.Vignette.length > 0))
                {
                    // Затемнение и виньетка по ходу анимации (игрок задыхается) - до затемнения перед возвратом к сохранению.
                    float until = killClip.FadeAt > 0f ? killClip.FadeAt : killClip.Duration;
                    NpcScreenFade.PlayDarknessAsync(killClip.Darkness, killClip.Vignette, until, KillClipTimer(killClip.AnimatorState),
                        destroyCancellationToken).Forget();
                }
            }
            else
            {
                // Поедание: бот стоит над игроком с действием 'Kill', пока не придёт другая команда (или перезагрузка).
                PlayAction("Kill", 0f, NpcStateId.Perform);

                if (isSeated)
                {
                    SetPose(seatedPosition, seatedRotation, 0f);
                }
            }

            if (m_ReturnToLastSaveOnKill)
            {
                // Дальше загрузка сохранения: до неё бот не выполняет команд (граф, сюжет, триггеры).
                m_IsAwaitingReload = true;
                DeathSequenceAsync(hasKillClip ? killClip.FadeAt : m_ReturnToLastSaveDelay).Forget();
            }

            if (m_CalmDownAfterKillDelay > 0f)
            {
                CalmDownAfterKillAsync(KillCount).Forget();
            }
        }

        private async UniTaskVoid CalmDownAfterKillAsync(int killNumber)
        {
            await UniTask.Delay(TimeSpan.FromSeconds(m_CalmDownAfterKillDelay), cancellationToken: destroyCancellationToken);

            // Пока бот "ел", сюжет мог дать ему другую команду - тогда её не перебиваем.
            bool isEating = CurrentState == NpcStateId.Perform && (m_Blackboard.PerformKey == "Kill" || m_IsKilling);
            bool isStillAfterThisKill = KillCount == killNumber
                                        && (isEating || CurrentState == NpcStateId.Idle || CurrentState == NpcStateId.Attack);

            if (isActiveAndEnabled && isStillAfterThisKill)
            {
                LoseInterest();
            }
        }

        /// <summary>
        /// Смерть игрока: поедание -> затемнение экрана -> возврат к последнему сохранению
        /// (без ядра игры с сохранениями - перезагрузка сцены).
        /// </summary>
        /// <summary>
        /// Анимация убийства из профиля (случайная из отмеченных в m_KillAnimations) и кость глаз игрока в скелете бота.
        /// False - подходящих анимаций нет или в скелете нет такой кости (тогда убийство как раньше).
        /// </summary>
        private bool TryGetKillClip(out NpcKillClip clip, out Transform eye)
        {
            clip = default;
            eye = null;
            var profile = CurrentAnimations;

            if (profile == null || m_Animator == null || !profile.HasKillClips)
            {
                return false;
            }

            if (!profile.TryGetRandomKillClip(FitsKill, out clip) && !TryGetRoomiestKillClip(profile, out clip))
            {
                return false;
            }

            eye = FindChild(m_Animator.transform, profile.KillEyeBone);

            if (eye == null)
            {
                Debug.LogWarning($"[NPC] {name}: в скелете нет кости '{profile.KillEyeBone}' - убийство без анимации от первого лица.", this);
            }

            return eye != null;
        }

        /// <summary>
        /// Анимация убийства не вставая из профиля (INpcReachKillAnimation) и кость глаз игрока в скелете бота.
        /// False - анимации нет, она выключена в профиле или в скелете нет такой кости.
        /// </summary>
        private bool TryGetReachKillClip(out NpcKillClip clip, out Transform eye)
        {
            clip = default;
            eye = null;
            var profile = CurrentAnimations;
            var reachKill = profile is INpcReachKillAnimation animations ? animations.ReachKill : default;

            if (m_Animator == null || !reachKill.IsUsed)
            {
                return false;
            }

            clip = reachKill;
            eye = FindChild(m_Animator.transform, profile.KillEyeBone);

            if (eye == null)
            {
                Debug.LogWarning($"[NPC] {name}: в скелете нет кости '{profile.KillEyeBone}' - убийство не вставая без анимации.", this);
            }

            return eye != null;
        }

        /// <summary>
        /// Время анимации убийства (с от её начала): пока аниматор в её состоянии - по нему (затемнение идёт ровно с
        /// картинкой, даже если кадр подвис); до входа в состояние и после выхода из него - по часам с момента поимки.
        /// </summary>
        private Func<float> KillClipTimer(string state)
        {
            float startTime = Time.time;

            return () =>
            {
                if (m_Animator != null)
                {
                    var info = m_Animator.GetCurrentAnimatorStateInfo(0);

                    if (info.IsName(state))
                    {
                        return info.normalizedTime * info.length;
                    }
                }

                return Time.time - startTime;
            };
        }

        /// <summary>
        /// Анимация убийства подходит: отмечена в инспекторе (ничего не отмечено - подходит любая) и ей хватает места.
        /// </summary>
        private bool FitsKill(NpcKillClip clip)
        {
            return IsKillAnimationChosen(clip.AnimatorState) && HasRoomForKill(clip, out _);
        }

        /// <summary>
        /// Ни одной отмеченной анимации убийства не хватает места - берётся та, где места больше всего: путь головы игрока
        /// заходит за стену или мебель меньше всех. False - отмеченных анимаций в профиле нет (или они там выключены).
        /// </summary>
        private bool TryGetRoomiestKillClip(NpcAnimationProfileSO profile, out NpcKillClip clip)
        {
            clip = default;
            bool isFound = false;
            float bestShortage = float.MaxValue;
            string report = string.Empty;

            foreach (var candidate in profile.KillClips)
            {
                if (!candidate.IsUsed || !IsKillAnimationChosen(candidate.AnimatorState))
                {
                    continue;
                }

                HasRoomForKill(candidate, out float shortage);
                report += $" '{candidate.AnimatorState}' {shortage:F2} м;";

                if (shortage < bestShortage)
                {
                    bestShortage = shortage;
                    clip = candidate;
                    isFound = true;
                }
            }

            if (isFound)
            {
                Debug.Log($"[NPC] {name}: ни одной анимации убийства не хватает места - выбрана '{clip.AnimatorState}', у неё места " +
                          $"больше всего. Насколько путь головы игрока заходит за стену или мебель:{report}", this);
            }

            return isFound;
        }

        /// <summary>
        /// Анимация убийства отмечена в m_KillAnimations. Ничего не отмечено - подходит любая.
        /// </summary>
        private bool IsKillAnimationChosen(string animatorState)
        {
            return m_KillAnimations == null || m_KillAnimations.Length == 0 || Array.IndexOf(m_KillAnimations, animatorState) >= 0;
        }

        /// <summary>
        /// Хватит ли места под анимацию убийства: путь головы игрока (NpcKillClip.EndOffset) от того места, где он стоит,
        /// свободен - нет стены или мебели (кроме самого бота и игрока). shortage - на сколько метров этот путь (с запасом)
        /// заходит за первую преграду на нём; 0 - места хватает.
        /// </summary>
        private bool HasRoomForKill(NpcKillClip clip, out float shortage)
        {
            shortage = 0f;
            var player = m_Blackboard?.PlayerTransform;

            if (player == null || clip.EndOffset == Vector2.zero)
            {
                return true;
            }

            var towardBot = transform.position - player.position;
            towardBot.y = 0f;
            towardBot = towardBot.sqrMagnitude > 0.0001f ? towardBot.normalized : player.forward;
            var right = Vector3.Cross(Vector3.up, towardBot);
            var offset = right * clip.EndOffset.x + towardBot * clip.EndOffset.y;
            float length = offset.magnitude + KillSpaceMargin;
            var direction = offset.normalized;
            float free = length;
            bool hasRoom = true;

            foreach (float height in s_KillSpaceHeights)
            {
                var hits = Physics.SphereCastAll(player.position + Vector3.up * height, KillSpaceRadius, direction, length,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

                foreach (var hit in hits)
                {
                    if (!hit.collider.transform.IsChildOf(transform) && !hit.collider.transform.IsChildOf(player))
                    {
                        hasRoom = false;
                        free = Mathf.Min(free, hit.distance);
                    }
                }
            }

            shortage = length - free;
            return hasRoom;
        }

        private static Transform FindChild(Transform root, string childName)
        {
            if (root.name == childName)
            {
                return root;
            }

            foreach (Transform child in root)
            {
                var found = FindChild(child, childName);

                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }

        /// <summary>
        /// Сразу встать лицом к игроку на distance метров от него (по полу): так начинается анимация убийства.
        /// </summary>
        private void SnapToPlayer(float distance)
        {
            var player = m_Blackboard?.PlayerTransform;

            if (player == null)
            {
                return;
            }

            var away = transform.position - player.position;
            away.y = 0f;
            away = away.sqrMagnitude > 0.0001f ? away.normalized : -player.forward;
            var position = player.position + away * distance;

            // На подъёме пол под ботом выше, чем под игроком, - бот стоит на нём, а не в нём по колено.
            if (m_IsGrabbingOnSlope)
            {
                position.y = FloorHeight(position, distance);
            }

            SetPose(position, Quaternion.LookRotation(-away), 0f);
        }

        /// <summary>
        /// Высота пола под точкой, если он не ниже неё и не выше чем на maxRise (м): сам бот и игрок не в счёт. Пола там
        /// нет - высота самой точки.
        /// </summary>
        private float FloorHeight(Vector3 position, float maxRise)
        {
            float height = position.y;
            int count = Physics.RaycastNonAlloc(position + Vector3.up * maxRise, Vector3.down, s_LineHits, maxRise,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

            for (int i = 0; i < count; i++)
            {
                var hitTransform = s_LineHits[i].transform;

                if (!hitTransform.IsChildOf(transform) && !hitTransform.IsChildOf(m_Blackboard.PlayerTransform))
                {
                    height = Mathf.Max(height, s_LineHits[i].point.y);
                }
            }

            return height;
        }

        /// <summary>
        /// Анимация убийства с первого кадра и без перехода, как на витрине. Аниматор сразу встаёт в её кадр 0
        /// (Animator.Update(0)) - кость глаз игрока уже в позе начала анимации.
        /// </summary>
        private void PlayKillClipFromStart(string animatorState)
        {
            var animator = m_AnimatorDriver.Animator;

            if (animator == null || !animator.isActiveAndEnabled)
            {
                return;
            }

            animator.Play(animatorState, 0, 0f);
            animator.Update(0f);
        }

        /// <summary>
        /// Анимация убийства от первого лица началась или закончилась. Пока она идёт, голова монстра - ровно как в анимации
        /// (как на витрине): поворот головы к игроку (MonsterHeadLook) выключен.
        /// </summary>
        private void SetKilling(bool isKilling)
        {
            if (m_HeadLook != null && isKilling != m_IsKilling)
            {
                if (isKilling)
                {
                    m_WasHeadLookEnabled = m_HeadLook.enabled;
                    m_HeadLook.enabled = false;
                }
                else
                {
                    m_HeadLook.enabled = m_WasHeadLookEnabled;
                }
            }

            m_IsKilling = isKilling;
        }

        private async UniTaskVoid DeathSequenceAsync(float delay)
        {
            var token = destroyCancellationToken;
            await UniTask.Delay(TimeSpan.FromSeconds(delay), cancellationToken: token);
            await NpcScreenFade.FadeOutAsync(m_KillFadeDuration, token);

            var checkpointService = BinController.GetContext()?.GetBean<IPlayerCheckpointService>();

            if (checkpointService != null)
            {
                checkpointService.ReturnToLastSave();
                return;
            }

            if (!m_ReloadSceneWithoutSave)
            {
                Debug.LogWarning($"[NPC] {name}: игрок убит, но в сцене нет IPlayerCheckpointService (PlayerCheckpointController ядра игры) - " +
                                 "вернуться к сохранению нельзя (например, сцена запущена сама по себе, без ядра).", this);
                // Загрузки не будет - бот снова слушает команды.
                m_IsAwaitingReload = false;
                return;
            }

            LogDebug("сохранений нет - перезагружаю сцену");
            NpcScreenFade.ReloadActiveScene();
        }

        public void RaiseReachedChaseStart()
        {
            StorySignals.Raise(m_ChaseStartedSignal);
        }

        /// <summary>Вызывается NpcPatrolState, когда бот дошёл до конца незацикленного маршрута патрулирования.</summary>
        public void RaisePatrolRouteCompleted()
        {
            //m_OnPatrolRouteCompletedChannel?.Raise();
        }

        /// <summary>Игрок взаимодействовал с ботом (NpcInteractionPoint).</summary>
        public void NotifyPlayerInteracted()
        {
            InteractedCount++;
            LogDebug("игрок взаимодействовал с ботом");
        }

        public void NotifyArrived(string pointKey)
        {
            ArrivedCount++;
            LastArrivedPointKey = pointKey;
            LogDebug($"дошёл до точки '{pointKey}'");
        }

        public void NotifyActionFinished()
        {
            ActionFinishedCount++;
            FinishedActionSerial = ActionSerial;
        }

        /// <summary>
        /// Звук убийства: свои дорожки анимации; их нет - общее действие 'Kill' из профиля звуков.
        /// </summary>
        private void PlayKillSound(NpcKillClip clip)
        {
            if (NpcActionSound.HasAny(clip.Sounds))
            {
                m_Audio?.PlayAction(clip.Sounds);
                return;
            }

            PlayAnimationSound("Kill");
        }

        /// <summary>
        /// Анимация и звук по ключу из профилей текущего облика/типа бота.
        /// Ключа нет в профиле анимаций, но в контроллере аниматора есть триггер или состояние с именем ключа - сыграет оно.
        /// </summary>
        public void PlayAnimationSound(string key)
        {
            PlayKey(key, false);
        }

        /// <summary>
        /// То же для действия в движении (крадётся к игроку): движение бота анимацию не прерывает, пока не придёт новое действие
        /// или <see cref="EndMovingAnimation"/>.
        /// </summary>
        public void PlayMovingAnimationSound(string key)
        {
            PlayKey(key, true);
        }

        /// <summary>Действие в движении закончилось: нового нет - бот на ходу вернётся к обычной ходьбе.</summary>
        public void EndMovingAnimation()
        {
            m_AnimatorDriver.EndMovingAction();
        }

        private void PlayKey(string key, bool isMovingAction)
        {
            if (string.IsNullOrEmpty(key))
            {
                return;
            }

            var animations = CurrentAnimations;
            var sounds = CurrentSounds;
            string state = animations != null ? animations.GetAnimatorState(key) : key;

            if (m_StateMachine == null)
            {
                // Вызов до старта бота (например из взаимодействия) - аниматор ещё не привязан.
                m_AnimatorDriver.Bind(m_Animator);
            }

            m_AnimatorDriver.TrySetTrigger(state, isMovingAction: isMovingAction);

            if (sounds != null && sounds.TryGetAction(key, out var action))
            {
                m_Audio?.PlayAction(action);
            }
        }

        /// <summary>
        /// Только звук по ключу из профиля звуков, без аниматора: анимацию вызывающий уже запустил сам (проход проёма, перелаз).
        /// startTime - с какой секунды клипа анимация началась, звук сдвигается на столько же. Ключа в профиле нет - тишина.
        /// </summary>
        public void PlayActionSound(string key, float startTime = 0f)
        {
            var sounds = CurrentSounds;

            if (!string.IsNullOrEmpty(key) && sounds != null && sounds.TryGetAction(key, out var action))
            {
                m_Audio?.PlayAction(action, startTime);
            }
        }

        /// <summary>Шаг (событие анимации, NpcAnimationEventRelay).</summary>
        public void PlayFootstep()
        {
            m_Audio?.PlayFootstep(FootstepSpeed);
        }

        public void LogDebug(string message)
        {
            if (m_DebugLog)
            {
                Debug.Log($"[NPC] {name}: {message}", this);
            }
        }

        // ---------------------------------------------------------------
        // Отладка в сцене: конус обзора, где видел игрока, область поиска, цель.
        // ---------------------------------------------------------------

        private void OnDrawGizmosSelected()
        {
            if (m_Definition == null)
            {
                return;
            }

            var eye = transform.position + Vector3.up * m_Definition.EyeHeight;
            Gizmos.color = CanSeePlayer ? new Color(1f, 0.2f, 0.2f) : new Color(1f, 0.9f, 0.2f);
            DrawViewCone(eye);

            if (m_Blackboard == null)
            {
                return;
            }

            if (m_Blackboard.HasLastKnownPlayerPosition)
            {
                Gizmos.color = Color.red;
                Gizmos.DrawWireSphere(m_Blackboard.LastKnownPlayerPosition + Vector3.up * 0.1f, 0.3f);
            }

            if (CurrentState == NpcStateId.Search)
            {
                Gizmos.color = new Color(1f, 0.6f, 0f);
                DrawCircle(m_Blackboard.SearchCenter, m_Definition.SearchRadius);
            }

            if (CurrentState == NpcStateId.MoveTo)
            {
                Gizmos.color = Color.cyan;
                Gizmos.DrawLine(transform.position, m_Blackboard.MoveTarget);
                Gizmos.DrawWireSphere(m_Blackboard.MoveTarget, 0.25f);
            }

            if (m_Perception != null && CanSeePlayer)
            {
                Gizmos.color = Color.red;
                Gizmos.DrawLine(m_Perception.LastEyePosition, m_Perception.LastTargetPosition);
            }
        }

        private void DrawViewCone(Vector3 eye)
        {
            float distance = m_Definition.ViewDistance;
            float halfAngle = Mathf.Clamp(m_Definition.ViewHalfAngle, 0f, 180f);
            const int segments = 24;
            var previous = eye + Quaternion.Euler(0f, -halfAngle, 0f) * transform.forward * distance;
            Gizmos.DrawLine(eye, previous);

            for (int i = 1; i <= segments; i++)
            {
                float angle = Mathf.Lerp(-halfAngle, halfAngle, i / (float)segments);
                var next = eye + Quaternion.Euler(0f, angle, 0f) * transform.forward * distance;
                Gizmos.DrawLine(previous, next);
                previous = next;
            }

            Gizmos.DrawLine(eye, previous);
        }

        private static void DrawCircle(Vector3 center, float radius)
        {
            const int segments = 32;
            var previous = center + new Vector3(radius, 0.1f, 0f);

            for (int i = 1; i <= segments; i++)
            {
                float angle = i * Mathf.PI * 2f / segments;
                var next = center + new Vector3(Mathf.Cos(angle) * radius, 0.1f, Mathf.Sin(angle) * radius);
                Gizmos.DrawLine(previous, next);
                previous = next;
            }
        }

#if UNITY_EDITOR
        private void OnDrawGizmos()
        {
            if (!Application.isPlaying || m_StateMachine == null)
            {
                return;
            }

            string label = $"{name}\n{CurrentState}" +
                           (IsHunting ? " (сюжетная погоня)" : string.Empty) +
                           (IsRelentless ? " (не сбрасывается)" : string.Empty) +
                           (IsAggressive ? " · агрессивен" : string.Empty) +
                           (m_AngerMeter != null ? $"\nзлость {Anger:P0}" : string.Empty);
            UnityEditor.Handles.Label(transform.position + Vector3.up * 2.3f, label);
        }
#endif
    }

    // ---------------------------------------------------------------------
    // Ниже - исходный рецепт сборки ботов через старый сюжетный менеджер (StoryManager + UnityEvent).
    // Он по-прежнему работает (так собран сотрудник газовой службы в LoacationMain). Новые варианты -
    // свой граф бота (NpcGraphRunner, шаги графа "NPC/..."), шкала злости, поиск, облики - см. описания
    // классов NpcGraphRunner, NpcTypeDefinitionSO, NpcAppearance.
    // ---------------------------------------------------------------------
    // Как собрать три примера из задачи, используя только данные/инспектор
    // и композицию поведений (NpcInteractionPoint + INpcInteractionBehaviour),
    // НЕ наследование от NpcController:
    //
    // 1) Мирный сотрудник газовой службы:
    //    Definition: AggressionMode=Fixed, StartsAggressive=false, CanOpenDoors=false.
    //    InitialState=Idle. Рядом с ботом - NpcInteractionPoint со ссылкой на
    //    NpcDocumentCheckBehaviour (m_HasForgedDocuments=false). На воротах -
    //    StoryEventChannelListener, который по открытию ворот вызывает
    //    ForcePatrol() (отдельная NpcPatrolRoute из одной точки = "подойти к
    //    игроку"). После проверки документов NpcDocumentCheckBehaviour поднимает
    //    m_OnDocumentsValidChannel - сюжетная ветка (StoryEventCondition) ждёт
    //    этот канал, затем открывает ворота, что через StoryEventChannelListener
    //    вызывает ForcePatrol() бота с маршрутом "дойти до игрока и отдать посылку".
    //    Сценарий "ворота открыты и бот может достать игрока" реализуется через
    //    AggressionMode=Manual: StoryEventChannelListener на "ворота открыты,
    //    документы не проверялись" вызывает SetAggressiveOn() + ForceChase().
    //
    // 2) Мимик:
    //    Тот же NpcController/Definition, что и у "нормального" сотрудника
    //    (внешне и в Patrol/Idle/Observe неотличим), AggressionMode=Manual.
    //    Единственная разница - на NpcInteractionPoint подключена ДРУГАЯ
    //    настройка NpcDocumentCheckBehaviour (m_HasForgedDocuments=true).
    //    Как только документы проверены -> m_OnDocumentsForgedChannel.Raise()
    //    ловится StoryEventChannelListener, который вызывает SetAggressiveOn()
    //    + ForceChase() (у мимика ChaseStopsOnlyByStory=true, чтобы "не
    //    успокаивался", пока сюжет явно не вызовет ForceIdle()). Никакого
    //    нового кода/наследника не потребовалось - только другой набор
    //    компонентов-поведений на префабе.
    //
    // 3) Симулякр:
    //    AggressionMode=InfectionZoneLinked (агрессия включается сама выше
    //    порога заражения зоны) ИЛИ AggressionMode=Manual, если шкалу агрессии
    //    ведёт отдельный скрипт-триггер (реагирующий на действия игрока через
    //    UnityEvent), который при заполнении шкалы вызывает SetAggressiveOn().
    //    У симулякра NpcInteractionPoint скорее всего не нужен вообще (нет
    //    реакции на взаимодействие) - компонент просто не добавляется на
    //    префаб. Само "мытьё посуды" - обычная NpcPatrolRoute из 1-2 точек в
    //    Idle/Observe с анимацией по ключу "Idle"/"Wash".
    //
    // Итого: любое уникальное "что бот делает по интеракции" - это отдельный
    // маленький класс INpcInteractionBehaviour, подключаемый через
    // NpcInteractionPoint.m_Behaviour. NpcController остаётся один на всех
    // ботов и не знает ни о документах, ни о диалогах, ни о чём-либо ещё
    // специфичном для конкретного NPC.
    // ---------------------------------------------------------------------
}
