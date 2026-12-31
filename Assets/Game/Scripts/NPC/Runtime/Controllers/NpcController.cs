using System;
using Cysharp.Threading.Tasks;
using Game.Scripts.Contracts;
using Game.Scripts.InfectionZone.Runtime.Interfaces;
using Game.Scripts.InteractionObjects.Interfaces;
using Game.Scripts.NPC.External.View;
using Game.Scripts.NPC.Runtime.Core;
using Game.Scripts.NPC.Runtime.Data;
using Game.Scripts.NPC.Runtime.Interfaces;
using Game.Scripts.NPC.Runtime.States;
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
    ///
    /// Здесь - запуск бота, порядок кадра, команды и события. Остальное делают: что бот знает об игроке - <see cref="NpcPlayerTracker"/>,
    /// агрессию - <see cref="NpcAggression"/>, проходы (проём, перелезание, связь) - <see cref="NpcPassages"/>, стоять, пока
    /// анимация стоит, - <see cref="NpcBodyHold"/>, позу на точке - <see cref="NpcPose"/>, осмотр по сторонам -
    /// <see cref="NpcLookAround"/>, двери - <see cref="NpcDoorActions"/>, игрока в
    /// руках - <see cref="NpcPlayerHold"/>, бросок - <see cref="NpcGrabThrow"/>, убийство - <see cref="NpcPlayerKill"/>, удар глазами
    /// игрока - <see cref="NpcPlayerHit"/>, возврат к сохранению - <see cref="NpcDeathReturn"/>, звук - <see cref="NpcAudioPlayer"/>,
    /// поворот головы и рук к игроку - <see cref="NpcBodyAimView"/>, отладку в окне сцены - <see cref="NpcGizmosView"/>.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(150)]
    public class NpcController : MonoBehaviour, ISequence, IUpdateSequence, INpcStartReadiness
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
        // Игрока и ядра с сохранениями в сцене может не быть (меню, тестовая сцена).
        [Inject(IsOptional = true)] private IPlayerCapture m_PlayerCapture;
        [Inject(IsOptional = true)] private IPlayerThrow m_PlayerThrow;
        [Inject(IsOptional = true)] private IPlayerCheckpointService m_CheckpointService;

        private readonly NpcAnimatorDriver m_AnimatorDriver = new();
        private readonly NpcDoorwayTraversal m_Doorway = new();
        private readonly NpcClimbLinkTraversal m_Climb = new();
        private readonly NpcNavMeshLinkWalk m_LinkWalk = new();

        private NpcBlackboard m_Blackboard;
        private NpcStateMachine m_StateMachine;
        private NpcPerception m_Perception;
        private NpcPlayerTracker m_PlayerTracker;
        private NpcAggression m_Aggression;
        private NpcPassages m_Passages;
        private NpcBodyHold m_BodyHold;
        private NpcPose m_Pose;
        private NpcLookAround m_LookAround;
        private NpcDoorActions m_Doors;
        private NpcPlayerHold m_PlayerHold;
        private NpcGrabThrow m_GrabThrow;
        private NpcPlayerKill m_PlayerKill;
        private NpcPlayerHit m_PlayerHit;
        private NpcDeathReturn m_DeathReturn;
        private NpcAudioPlayer m_Audio;
        private NpcBodyAimView m_BodyAim;
        private float m_CurrentSpeed;
        private bool m_IsAwaitingReload;                          // убил игрока, дальше загрузка сохранения: команд не выполняет

        /// <summary>Смена состояния (from, to).</summary>
        public event Action<NpcStateId, NpcStateId> StateChanged;
        public event Action PlayerHit;
        public event Action PlayerKilled;

        public bool IsInitialized => m_StateMachine != null;
        public bool IsReadyToStart =>
            IsInitialized && (m_Agent == null || !m_Agent.isActiveAndEnabled || m_Agent.isOnNavMesh);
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
        public bool IsPlayerCaptured => m_PlayerCapture != null && m_PlayerCapture.IsCaptured;

        /// <summary>Идёт удар глазами игрока: его вид - в анимации удара (NpcTypeDefinitionSO.HitFromPlayerEyes).</summary>
        public bool IsHittingFromPlayerEyes => m_PlayerHit != null && m_PlayerHit.IsActive;

        /// <summary>Галочка "Хватать сразу" (m_GrabAtOnce).</summary>
        public bool GrabAtOnce => m_GrabAtOnce;

        /// <summary>Галочка "Обычные связи NavMesh своим ходом" (m_WalkNavMeshLinks).</summary>
        public bool WalkNavMeshLinks => m_WalkNavMeshLinks;

        /// <summary>Сколько секунд бот не видит игрока (0 - видит сейчас).</summary>
        public float TimeSincePlayerSeen => m_Blackboard?.TimeSincePlayerLastSeen ?? float.MaxValue;

        /// <summary>Сколько шагов бота прозвучало (для отладки и проверок).</summary>
        public int FootstepCount => m_Audio?.FootstepCount ?? 0;

        /// <summary>Последний прозвучавший шаг бота был беговым.</summary>
        public bool IsLastFootstepRunning => m_Audio?.IsLastFootstepRunning ?? false;

        /// <summary>Шкала злости 0..1 (только для режима "Шкала злости", иначе 0).</summary>
        public float Anger => m_Aggression?.Meter?.Anger.CurrentValue ?? 0f;

        /// <summary>Шкала злости заполнилась и бот шипит перед погоней.</summary>
        public bool IsThreatening => m_Aggression?.Meter != null && m_Aggression.Meter.IsThreatening.CurrentValue;

        /// <summary>Бот стоит в позе на точке (SnapToPoint) или плавно в неё входит/из неё выходит.</summary>
        public bool IsPosed => m_Pose != null && m_Pose.IsPosed;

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
        public int KillCount => m_PlayerKill?.Count ?? 0;
        public int ArrivedCount { get; private set; }
        public int InteractedCount { get; private set; }
        public int ActionFinishedCount { get; private set; }
        public int DoorBreakCount => m_Doors?.BreakCount ?? 0;
        public int ThrowCount => m_GrabThrow?.Count ?? 0;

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
            m_Aggression = new NpcAggression(m_Definition, m_Blackboard.Zone, this);
            m_Blackboard.AggressionSource = m_Aggression.Source;
            m_Blackboard.AngerMeter = m_Aggression.Meter;
            m_Perception = new NpcPerception(transform, m_Definition);
            m_Audio = new NpcAudioPlayer(m_AudioSource, EnsureSource(ref m_FootstepSource, "Footsteps"), EnsureSource(ref m_VoiceSource, "Voice"));
            m_AnimatorDriver.TransitionStarted += state => PlayActionSound(state);
            m_PlayerTracker = new NpcPlayerTracker(m_Blackboard, m_Perception);
            m_Passages = new NpcPassages(m_Blackboard, m_AnimatorDriver, m_Doorway, m_Climb, m_LinkWalk);
            m_BodyHold = new NpcBodyHold(m_Agent);
            m_Pose = new NpcPose(transform, m_Agent);
            m_LookAround = new NpcLookAround(this);
            m_PlayerHold = new NpcPlayerHold(this, m_Blackboard, m_Pose, m_PlayerCapture, m_Animator);
            m_BodyAim = new NpcBodyAimView(m_Blackboard, m_PlayerHold.IsClipPlaying);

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
            CreateClipActions();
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

        // Всё, что бот играет одной анимацией от начала до конца: двери, бросок, убийство, удар глазами игрока.
        private void CreateClipActions()
        {
            var clipAction = new NpcClipAction(this, m_StateMachine, m_AnimatorDriver, m_Pose, m_Animator);
            var stepPlanner = new NpcGrabStepPlanner(transform, m_Blackboard);
            var clipPicker = new NpcKillClipPicker(this, m_Blackboard, m_PlayerHold, m_Animator);
            m_Doors = new NpcDoorActions(this, m_Blackboard, m_StateMachine, m_Pose, clipAction);
            m_GrabThrow = new NpcGrabThrow(this, m_Blackboard, m_PlayerHold, m_Pose, clipAction, stepPlanner, m_PlayerThrow);
            m_PlayerKill = new NpcPlayerKill(this, m_Blackboard, m_PlayerHold, m_Pose, clipAction, clipPicker, m_Audio);
            m_PlayerHit = new NpcPlayerHit(this, m_Blackboard, m_PlayerHold, clipAction, m_AnimatorDriver);
            m_DeathReturn = new NpcDeathReturn(this, m_CheckpointService);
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

            m_Aggression.Meter?.SetStoryState(StorySignals.Current);
            m_AnimatorDriver.Restart();
            m_StateMachine.Reenter();
        }

        private void OnDisable()
        {
            m_Audio?.StopAll();
            // Бота убрали посреди удара - вид игрока не остаётся в его скелете.
            m_PlayerHit?.End();
        }

        private void OnDestroy()
        {
            if (m_Appearance != null)
            {
                m_Appearance.FormChanged -= OnFormChanged;
            }

            (m_Blackboard?.AggressionSource as IDisposable)?.Dispose();
            m_BodyAim?.Dispose();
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

        private AudioSource EnsureSource(ref AudioSource source, string objectName)
        {
            if (source == null)
            {
                source = NpcAudioPlayer.CreateSource(transform, objectName, m_AudioSource, CurrentSounds);
            }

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

            m_BodyHold.Release();
            m_PlayerTracker.Tick(deltaTime);

            if (m_Blackboard.AttackCooldownTimer > 0f)
            {
                m_Blackboard.AttackCooldownTimer -= deltaTime;
            }

            m_Aggression.Meter?.Tick(m_Blackboard.CanSeePlayer, m_Blackboard.ZoneInfectionLevel, deltaTime);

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
                m_Passages.FinishToGrab();
                m_StateMachine.Tick(deltaTime);
            }
            else if (!m_Passages.TryTick(CurrentAnimations, m_UseDoorwayAnimations, m_WalkNavMeshLinks, deltaTime))
            {
                m_StateMachine.Tick(deltaTime);
            }

            m_LookAround.Tick(deltaTime);
            m_PlayerHit.Tick(deltaTime);

            // В позе, в проёме и в ударе глазами игрока бота ведут они сами.
            if (m_FaceMoveDirection && !IsPosed && !m_Doorway.IsActive && !m_Climb.IsActive && !m_PlayerHit.IsActive)
            {
                NpcNavigation.FaceVelocity(transform, m_Agent, deltaTime);
            }

            m_CurrentSpeed = m_Passages.GetSpeed(deltaTime);

            // Бот пододвигается к игроку под анимацию удара - это не ходьба: анимация удара не прерывается.
            if (m_PlayerHit.IsActive)
            {
                m_CurrentSpeed = 0f;
            }

            float desiredSpeed = m_PlayerHit.IsActive ? 0f : m_Passages.DesiredSpeed;
            m_AnimatorDriver.Update(m_CurrentSpeed, desiredSpeed, m_StateMachine.CurrentStateId, m_Blackboard.IsAggressive, Anger);

            // В проходе, в позе и в ударе глазами игрока бота ведут они сами.
            if (m_AnimatorDriver.IsHoldingBody && !m_Passages.IsActive && !IsPosed && !m_PlayerHit.IsActive)
            {
                m_BodyHold.Hold(deltaTime);
            }

            m_Audio.UpdateFloor(transform.position, m_Blackboard.PlayerTransform);
            m_Audio.Tick(transform.position, FootstepSpeed, deltaTime);
            m_Pose.Tick(deltaTime);
            m_BodyAim.UpdateHeadLook(m_StateMachine.CurrentStateId);
        }

        /// <summary>
        /// Встать точно в точку (поза вне NavMesh: в ванне, на стуле, вплотную к раковине) - плавно, за NpcPose.BlendSeconds.
        /// Агент остаётся на ближайшем месте NavMesh и модель не двигает, пока поза не снята (<see cref="ClearPose"/>).
        /// </summary>
        public void SetPose(Transform point)
        {
            if (point != null)
            {
                m_Pose?.Set(point);
            }
        }

        /// <summary>
        /// Снять позу: модель плавно возвращается на ближайшее место NavMesh, потом агент снова её водит.
        /// </summary>
        public void ClearPose()
        {
            m_Pose?.Clear();
        }

        /// <summary>
        /// Между грудью бота и игроком нет препятствий: луч от груди бота до середины тела игрока не задевает
        /// коллайдеры окружения (свои коллайдеры бота и тело игрока не в счёт).
        /// </summary>
        public bool HasClearLineToPlayer()
        {
            return m_PlayerTracker != null && m_PlayerTracker.HasClearLine();
        }

        /// <summary>
        /// Увидел бы бот игрока, стоя в position лицом к нему (дальность и препятствия - как у его зрения).
        /// </summary>
        public bool CanSeePlayerFrom(Vector3 position)
        {
            return m_Perception != null && m_Perception.CanSeeFrom(position, m_Blackboard.PlayerTransform);
        }

        // Галочка "Хватать сразу": бот в погоне, знает, где игрок, и может напасть (в досягаемости, по высоте, луч чист).
        private bool CanGrabRightAway()
        {
            return m_StateMachine.CurrentStateId == NpcStateId.Chase
                   && (m_Blackboard.IsHunting || m_Blackboard.CanSeePlayer)
                   && NpcChaseState.CanAttack(m_Blackboard);
        }

        // Игрок рядом с телом посреди перелезания: оно кончается там, где тело, и бот сразу нападает. NavMesh там нет - на время
        // атаки бот стоит в позе; атака кончилась (удар, промах) - поза снимается, и он возвращается к агенту, на ближний
        // конец связи.
        private void GrabFromClimb(float deltaTime)
        {
            m_PlayerHold.IsOnSlope = m_Climb.IsToOtherFloor;
            m_Climb.FinishAtBody(m_Blackboard, m_AnimatorDriver);
            ChangeState(NpcStateId.Attack);
            m_Pose.Set(transform.position, transform.rotation, 0f);
            // Убийство - в этом же кадре: иначе кадр бот стоял бы у игрока в позе после перелезания.
            m_StateMachine.Tick(deltaTime);
            m_PlayerHold.IsOnSlope = false;
        }

        private void OnStateChanged(NpcStateId from, NpcStateId to)
        {
            if (from != to)
            {
                LogDebug($"{from} -> {to}");
            }

            m_BodyHold.Forget();

            // Поза на точке остаётся только пока бот занят своими делами, шипит, рычит или тянет руки (не вставая).
            if (to != NpcStateId.Patrol && to != NpcStateId.Threaten && to != NpcStateId.Roar && to != NpcStateId.Reach)
            {
                ClearPose();
            }

            // Команда пришла, пока бот проходил проём или перелезал: проход заканчивается сразу, там, где он стоит.
            if (from != to)
            {
                m_Passages.FinishClips();
            }

            // Связь перелезания "обратно только спокойным" - спокойному снова открыта.
            if (to == m_Blackboard.CalmState)
            {
                m_Climb.OpenWayBack(m_Blackboard);
            }

            // Анимация убийства и броска идёт, пока бот в действии (Perform); другая команда её заканчивает.
            if (from == NpcStateId.Perform && to != NpcStateId.Perform)
            {
                m_PlayerHold.SetClipPlaying(false);
            }

            // После удара бот стоит и ждёт (Idle) - анимация удара доигрывает; другая команда её заканчивает.
            if (to != NpcStateId.Attack && to != NpcStateId.Idle)
            {
                m_PlayerHit?.End();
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
            m_AnimatorDriver.SetWalkStates(animations is INpcWalkAnimations walk ? walk.WalkStates : null);
            m_AnimatorDriver.SetWalkClipSpeeds(animations is INpcWalkAnimationSpeed walkSpeed ? walkSpeed.WalkClipSpeeds : null);
            m_Climb.Bind(m_Agent, animations as INpcClimbAnimations);
            m_BodyAim.Bind(animator);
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

            if (m_Aggression == null || !m_Aggression.TrySetAggressive(value))
            {
                Debug.LogWarning($"{nameof(NpcController)} on '{name}': SetAggressive вызван, но AggressionMode не Manual и не AngerMeter.", this);
            }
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

            if (m_Aggression == null || !m_Aggression.TryAddAnger(delta))
            {
                Debug.LogWarning($"{nameof(NpcController)} on '{name}': AddAnger вызван, но AggressionMode не 'Шкала злости'.", this);
            }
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

            m_Passages?.FinishClips();
            m_Pose?.Drop();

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
            m_LookAround.Start(angle, period);
            LogDebug($"осматривается {seconds:0.#} с");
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

            return m_Doors.Break(door, clip);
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

            if (m_Doors == null || !m_Doors.CanSlam(door, clip) || IsCommandLocked(nameof(SlamDoorShut)))
            {
                door.SlamShutAndLock();
                LogDebug($"дверь '{door.name}' захлопнута сразу");
                return;
            }

            m_Doors.Slam(door, clip);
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
        /// разворота делает не больше одного шага (<see cref="NpcGrabStepPlanner"/>). Вид и тело игрока плавно переезжают от
        /// того места, где он стоял, к месту игрока в анимации (кость глаз в кадре 0) и приходят туда к GrabTime, когда
        /// руки берут его. Пока бот шагает, держит и бросает, его коллайдеры не толкают тело игрока.
        /// </summary>
        public bool GrabAndThrowPlayer(Transform throwPoint = null)
        {
            if (m_Blackboard == null || IsCommandLocked(nameof(GrabAndThrowPlayer)))
            {
                return false;
            }

            return m_GrabThrow.TryStart(throwPoint, CurrentAnimations);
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
            m_Aggression.CalmDownAfterChase();
            LogDebug("возвращается к спокойному поведению" + (m_Aggression.Meter != null ? $" (злость {Anger:P0})" : string.Empty));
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
        /// Дёрнуть запертую дверь: она трясётся (InteractionDoorView), но не открывается, бот играет действие
        /// 'DoorLockedTry'. Звучит удар бота, а если в профиле звуков его нет - сама дверь (InteractionDoorSound).
        /// </summary>
        public void TryLockedDoor(IInteractionDoor door, bool isChasing)
        {
            const string key = "DoorLockedTry";

            if (m_Definition.CanOpenDoors)
            {
                var sounds = CurrentSounds;
                bool hasOwnSound = sounds != null && sounds.TryGetAction(key, out var action) && NpcActionSound.HasAny(action);
                door.TryOpenBy(GetDoorOpener(isChasing), hasOwnSound);
            }

            PlayAnimationSound(key);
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
            m_BodyAim?.TrackReach();
        }

        /// <summary>
        /// Верх тела плавно возвращается в позу анимации: за duration секунд, а если она не задана - как при захвате игрока
        /// (MonsterReachAim).
        /// </summary>
        public void ReleaseReachAim(float duration = 0f)
        {
            m_BodyAim?.ReleaseReach(duration);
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

            var offset = m_BodyAim.ToReachSpace(Quaternion.Inverse(transform.rotation) * (player.position - transform.position));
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
        /// как при убийстве; отмечено NpcTypeDefinitionSO.HitFromPlayerEyes - удар он видит, как на витрине.
        /// true - игрок схвачен этим ударом.
        /// </summary>
        public bool TryCapturePlayerOnHit()
        {
            if (!m_CapturePlayerOnHit || m_Definition.AttackKind != NpcAttackKind.Hit || !m_PlayerHold.TryCaptureBeforeHit())
            {
                return false;
            }

            if (m_Definition.HitFromPlayerEyes)
            {
                m_PlayerHit.TryBegin(CurrentAnimations);
            }

            return true;
        }

        /// <summary>Бота перебили до удара - отпустить игрока, схваченного в начале удара.</summary>
        public void ReleaseCapturedPlayer()
        {
            m_PlayerHit.End();
            m_PlayerHold.Release();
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
            var kill = m_PlayerKill.Begin(isSeated, m_CapturePlayerOnKill, CurrentAnimations, m_KillAnimations);

            StorySignals.Raise(m_PlayerCaughtSignal);
            StorySignals.Raise(m_PlayerKilledSignal);
            m_OnPlayerKilled?.Invoke();
            PlayerKilled?.Invoke();

            m_PlayerKill.Play(kill);

            if (m_ReturnToLastSaveOnKill)
            {
                ReturnToLastSaveAsync(kill.HasClip ? kill.Clip.FadeAt : m_ReturnToLastSaveDelay).Forget();
            }

            if (m_CalmDownAfterKillDelay > 0f)
            {
                m_PlayerKill.CalmDownAsync(m_CalmDownAfterKillDelay).Forget();
            }
        }

        // До загрузки сохранения бот не выполняет команд (граф, сюжет, триггеры); загрузки не будет - снова слушает их.
        private async UniTaskVoid ReturnToLastSaveAsync(float delay)
        {
            m_IsAwaitingReload = true;

            if (!await m_DeathReturn.ReturnAsync(delay, m_KillFadeDuration, m_ReloadSceneWithoutSave))
            {
                m_IsAwaitingReload = false;
            }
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

        /// <summary>Действие по команде не нужно (дверь уже выбита): оно засчитано начатым и сразу законченным.</summary>
        public void SkipAction()
        {
            ActionSerial++;
            NotifyActionFinished();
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

            // Вид игрока ещё в анимации удара - она доигрывает, эта начнётся после неё. Звук - сразу.
            if (m_PlayerHit == null || !m_PlayerHit.TryDefer(state))
            {
                m_AnimatorDriver.TrySetTrigger(state, isMovingAction: isMovingAction);
            }

            if (sounds != null && sounds.TryGetAction(key, out var action))
            {
                m_Audio?.PlayAction(action);
            }
        }

        /// <summary>
        /// Только звук по ключу из профиля звуков, без аниматора: анимацию вызывающий уже запустил сам (проход проёма, перелаз,
        /// промежуточная анимация, охота поверху).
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

        /// <summary>Зацикленный звук действия стихает сразу, не дожидаясь другого зацикленного (клип, под который он звучал, сменился).</summary>
        public void StopActionLoops()
        {
            m_Audio?.StopLoops();
        }

        /// <summary>Голос состояния стихает и молчит до смены состояния (анимация со своим звуком идёт, а состояние прежнее).</summary>
        public void StopVoice()
        {
            m_Audio?.StopVoice();
        }

        /// <summary>
        /// Слышно ли бота с других этажей. Нет - только на своём, что бы ни стояло в профиле звуков. В сейв не пишется:
        /// после загрузки ставит граф бота (шаг "NPC/Set Heard From Other Floors").
        /// </summary>
        public void SetHeardFromOtherFloors(bool isHeard)
        {
            if (m_Audio != null)
            {
                m_Audio.IsHeardFromOtherFloors = isHeard;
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
            if (m_Definition != null)
            {
                NpcGizmosView.DrawSelected(this, m_Blackboard, m_Perception);
            }
        }

#if UNITY_EDITOR
        private void OnDrawGizmos()
        {
            if (Application.isPlaying && m_StateMachine != null)
            {
                NpcGizmosView.DrawLabel(this, m_Aggression.Meter != null);
            }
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
