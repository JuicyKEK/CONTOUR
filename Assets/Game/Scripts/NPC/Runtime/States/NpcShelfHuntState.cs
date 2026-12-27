using System;
using System.Collections.Generic;
using Game.Scripts.NPC.Runtime.Controllers;
using Game.Scripts.NPC.Runtime.Core;
using Game.Scripts.NPC.Runtime.Data;
using Game.Scripts.NPC.Runtime.Interfaces;
using Game.Scripts.Pickup;
using UnityEngine;
using UnityEngine.AI;

namespace Game.Scripts.NPC.Runtime.States
{
    /// <summary>
    /// Охота поверху - по верху стеллажей (анимации - INpcShelfHuntAnimations профиля, линии верха - NpcShelfLane):
    ///  1. Бот висит в углу под потолком (Corner Loop). Пока не дана команда Watch, просто висит; после неё - Corner Seconds
    ///     секунд или пока игрок на него не посмотрит (Player Looks), но не меньше Corner Min Seconds.
    ///  2. Выходит из угла на верх стеллажа (Corner Exit) и бежит к игроку по верху (Run): самый быстрый путь по линиям
    ///     и перелётам через проходы (NpcShelfNetwork), путь пересчитывается каждые Replan Seconds. Перелёт - вправо от
    ///     бота, поэтому перед ним бот поворачивается: до 50° - на бегу, до 135° - поворотом на краю (Turn Left/Right),
    ///     больше - разворотом на месте (Pull). Короткий шаг на соседнюю линию (до Step Max) - подтягиванием.
    ///  3. Прыжок на игрока (слова владельца: «пусть он не тянется к игроку чтобы его схватить, а просто быстро прыгает на
    ///     игрока с полок сверху, когда понимает что точно допрыгнет, и немного магнитится к игроку если тот отошел»).
    ///     Бот бежит к точке линии над игроком (игрок внизу не дальше Pounce Max Distance) и каждые 0,1 с проверяет прыжок:
    ///     игрок, даже убегая со своей наибольшей скоростью весь полёт, остаётся не дальше Pounce Max Distance + Pounce
    ///     Homing Max Offset; дуга полёта и место приземления свободны; у игрока на полу есть место под убийство (Kill Room -
    ///     коробки от её корня в убийстве; подбираемые предметы не мешают): поворот вдоль прохода или поперёк, до Kill Turn
    ///     Max в стороны; лежащего игрока может снести вдоль прохода до Kill Slide Max (путь головы свободен) - из мест, где
    ///     помещается, берётся с наименьшим сносом; место головы и пути камеры игрока (Kill Player Room) свободно всегда.
    ///     Свесилась над игроком Kill Force Seconds, а чистого места нет - прыгает всё равно, туда, где её коробки меньше
    ///     всего заходят в преграды. Снос - по ходу падения (Kill Slide Seconds убийства). Полёт - Pounce Flight Seconds по дуге,
    ///     цель на лету сдвигается к игроку (Pounce Homing Speed, не дальше Pounce Homing Max Offset). Долетел (игрок не
    ///     дальше Pounce Hit Radius от точки удара) - убийство: кадр 0 - момент удара (NpcController.KillInReach, вид игрока
    ///     переезжает в кость глаз за Reach Pull Duration). Промах - на пол и сразу обратно на ближайший верх.
    ///     Игрок дальше от всех линий - бот ждёт на ближайшей к нему точке, свесившись в проход (Hang: держит конец Hang In,
    ///     не тянется), пока прыжок не станет возможным.
    /// Бот на охоте вне NavMesh: агент выключен, бота ведёт это состояние. Масштаб модели на охоте - Hunt Scale профиля.
    /// </summary>
    public sealed class NpcShelfHuntState : NpcState
    {
        /// <summary>Настройки охоты (заполняет поведение бота).</summary>
        public sealed class Settings
        {
            public Animator Animator;
            public Transform Model;
            public IReadOnlyList<NpcShelfLane> Lanes;
            public Transform Corner;
            public INpcPlayerCheck PlayerLooks;
            public float CornerSeconds = 10f;
            public float CornerMinSeconds = 1f;
            public float MinLeap = 0.5f;
            public float MaxLeap = 4.5f;
            public float StepMax = 1.2f;
            public float EndMargin = 0.3f;
            public float ReplanSeconds = 0.5f;

            public float PounceMaxDistance = 3.5f;
            public float PounceMaxDrop = 4.5f;
            public float PounceFlightSeconds = 0.3f;
            public float PounceArcHeight = 0.3f;
            public float PounceHomingSpeed = 5f;
            public float PounceHomingMaxOffset = 1f;
            public float PounceHitRadius = 0.6f;
            public float PounceBodyRadius = 0.35f;
            public float PounceCooldown = 1f;

            /// <summary>
            /// Место под убийство: коробки от её корня в убийстве, по его повороту (ни одна ни во что не входит). По умолчанию - по
            /// клипу ANIM-B 24.12: Z от -1,0 до 2,25. Хвост в ударе (0-0,3 с) уходит до 2,24 м за корень, но дальше 1,0 м за корнем
            /// из глаз игрока не видно ни в одном из 107 проверенных кадров - эта часть не проверяется нарочно.
            /// </summary>
            public IReadOnlyList<NpcKillRoomBox> KillRoom = new[] { NpcKillRoomBox.Make(1.54f, -1.65f, 2.53f, 0.1f, 2.72f) };

            /// <summary>Место головы и пути камеры лежащего игрока (от её корня): свободно всегда, даже при прыжке через силу.</summary>
            public NpcKillRoomBox KillPlayerRoom = NpcKillRoomBox.Make(0.5f, 0.96f, 2.18f, 0.1f, 1.74f);

            /// <summary>Игрока при ударе сносит вдоль прохода не дальше этого (м).</summary>
            public float KillSlideMax = 1f;

            /// <summary>Снос - по ходу падения: с какой (X) по какую (Y) секунду убийства (по клипу: с 0,12 по 1,10 - вместе с падением игрока).</summary>
            public Vector2 KillSlideSeconds = new Vector2(0.03f, 0.6f);

            /// <summary>Поворот убийства от прохода (и поперёк него) до стольких градусов.</summary>
            public float KillTurnMax = 15f;

            /// <summary>Свесилась над игроком столько секунд без чистого места - прыгает с наименьшим заходом в преграды (0 - никогда).</summary>
            public float KillForceSeconds = 3f;

            /// <summary>Наибольшая скорость игрока (м/с) - из его настроек.</summary>
            public Func<float> PlayerSpeed;

            /// <summary>Убийство начинается (имя его анимации): показать манекен игрока.</summary>
            public Action<string> KillStarting;

            /// <summary>
            /// Быстрая охота (заказ владельца 26.12, числа - SellerTentacleSettings): ход в Tempo раз быстрее (охота, аниматор, вид щупалец),
            /// вместо свешивания - ожидание на верху в стойке щупалец лицом к игроку, прыжок проверяется каждый кадр, замах - за Pounce Start
            /// Seconds, клип полёта - быстрее в Pounce Flight Tempo раз, после приземления - подтягивание к игроку. False - как было.
            /// </summary>
            public bool FastHunt;

            /// <summary>Быстрая охота: во столько раз быстрее бег, переходы, повороты, выход из угла, подъём после промаха.</summary>
            public float Tempo = 1f;

            /// <summary>Быстрая охота: замах Pounce Start играется за столько секунд (0 - в темпе Tempo).</summary>
            public float PounceStartSeconds;

            /// <summary>Быстрая охота: клип полёта играется быстрее во столько раз (полёт короче, чем тот, под который клип).</summary>
            public float PounceFlightTempo = 1f;

            /// <summary>Быстрая охота: после приземления подтягивается к игроку за столько секунд (0 - нет), не дальше Land Slide Max (м).</summary>
            public float LandSlideSeconds;
            public float LandSlideMax;

            /// <summary>Подтягивание: места, откуда до игрока (где он будет к концу подтягивания) не дальше этого (м).</summary>
            public float LandRestMax = 1f;
        }

        private enum Phase
        {
            Corner,
            Clip,
            Run,
            Rotate,
            Hang,
            Pounce,
            Killed
        }

        private enum After
        {
            Step,
            Land,
            Replan,
            Hang,
            Goal,
            Climb
        }

        private enum GoalKind
        {
            Pounce,
            Hang
        }

        private struct GoalInfo
        {
            public GoalKind Kind;
            public float Sign;
        }

        // Поворот до стольких градусов - на бегу, до TurnMaxDegrees - поворотом на краю, больше - разворотом на месте.
        private const float SkidDegrees = 50f;
        private const float TurnMaxDegrees = 135f;
        private const float TurnSpeed = 360f;
        private const float PivotSeconds = 0.6f;
        private const float FadeSeconds = 0.15f;
        private const float ExitFadeSeconds = 0.3f;
        private const float SampleStep = 1f;
        // Сдвиг по линии до стольких метров перед перелётом - без разворота (половина шага точек перелётов).
        private const float ShortShift = SampleStep * 0.5f;
        // Цели "ждать, свесившись" хуже любой цели "прыгнуть": к ним бот идёт, только если прыгнуть неоткуда.
        private const float HangPenalty = 1000f;
        // Игрок должен быть внизу: ниже верха хотя бы на столько (м).
        private const float MinDrop = 1f;
        // Ждёт, свесившись, пока лучшая цель - на этой же линии ближе этого (м) и с той же стороны.
        private const float HangKeepDistance = 1f;
        private const int MaxChain = 8;
        // Свесившись, держит Hang In на этой доле клипа: в контроллере за его концом - Edge_Hang_Reach (тянется).
        private const float HangHoldTime = 0.95f;
        // Прыжок проверяется раз в столько секунд.
        private const float PounceCheckSeconds = 0.1f;
        // Висит над игроком, а поиск места столько раз подряд кончился отказом, который прыжок через силу не лечит (нет места
        // лежащему игроку, дальность, высота, полёт, пол), и висит не меньше UselessMinHangSeconds (будто целится) - с этой линии
        // при этом месте игрока прыжка нет: линия не цель, бот идёт к другой. Отказ, который лечит сила (дуга, её тело при сносе), -
        // так же после прыжка через силу (Kill Force Seconds): столько же отказов подряд или UselessExtraSeconds сверх.
        private const int UselessRefusals = 2;
        private const float UselessMinHangSeconds = 1f;
        private const float UselessExtraSeconds = 3f;
        // Игрок сдвинулся дальше этого (м) от места, где линии отмечены бесполезными, - отметки забываются.
        private const float UselessPlayerMove = 0.75f;
        // Точек дуги полёта для проверки, что она свободна.
        private const int ArcSamples = 10;
        // Игрок не дальше этого по высоте от места удара (м) - попадание.
        private const float HitHeightTolerance = 1f;
        // «Точно допрыгнет»: что останется после магнита в худшем случае - не больше этой доли Pounce Hit Radius (запас на кадры).
        private const float HitMargin = 0.9f;
        // Лежащий игрок может оказаться в стороне от места, где его сбили (поперёк прохода, м): ближе к середине прохода.
        private static readonly float[] KillShifts = { 0f, 0.25f, -0.25f, 0.5f, -0.5f };
        // Снос вдоль прохода - шагами по столько (м), до Kill Slide Max.
        private const float KillSlideStep = 0.25f;
        // Поворот убийства от прохода: доли Kill Turn Max.
        private static readonly float[] KillTurnSteps = { 0f, 0.5f, -0.5f, 1f, -1f };
        // Поворот за полёт больше стольких градусов выглядит как волчок: в поиске - место с другим поворотом, если найдётся
        // среди стольких следующих мест.
        private const float PounceSpinDegrees = 120f;
        private const int SpinSearchCandidates = 80;
        // Путь головы игрока при сносе: полоса шириной 0,4 м на высоте 0,8-1,7 м от места, где стоял, до места, где лежит.
        private const float SlidePathHalfWidth = 0.2f;
        private const float SlidePathBottom = 0.8f;
        private const float SlidePathTop = 1.7f;
        // Насколько её коробки заходят в преграды (прыжок через силу): коробка режется на клетки по столько (м) в длину, 3 - поперёк.
        private const float OverlapCellLength = 0.4f;
        // Прыжок через силу: заход в преграды меряется не больше чем для стольких мест (самые малые сносы).
        private const int ForceMaxCandidates = 40;
        // Поиск места растянут по кадрам: не дольше стольких миллисекунд за кадр - на все вызовы поиска в этом кадре (хотя бы
        // одно место за кадр).
        private const float PlanBudgetMs = 0.2f;
        // Поиск идёт дальше с того места, где остановился, пока игрок и она сдвинулись меньше этого (м); иначе - заново.
        private const float PlanRestartDistance = 0.25f;
        // Подтягивание после приземления (быстрая охота): мест на отрезке до игрока, где проверяется место под убийство.
        private const int LandSlideSamples = 8;
        // Преграда между ней и игроком при подтягивании - только то, что пересекает центральные лучи от неё к игроку на этих высотах
        // от пола (м); пол (поверхность нормалью вверх) - не преграда.
        private const float LineLowHeight = 0.5f;
        private const float LineHighHeight = 1.2f;
        private const float FloorNormalY = 0.7f;
        // Скорость игрока для предсказания (подтягивание): сглаживается примерно за столько секунд; шаг за кадр больше TeleportStep (м) -
        // перенос, а не бег (скорость - ноль).
        private const float PlayerVelocitySmoothing = 0.1f;
        private const float TeleportStep = 1f;

        private readonly Settings m_Settings;
        private readonly List<NpcShelfNetwork.Goal> m_Goals = new();
        private readonly List<GoalInfo> m_GoalInfos = new();
        private readonly List<NpcShelfNetwork.Step> m_Path = new();

        private NpcBlackboard m_Blackboard;
        private INpcShelfHuntAnimations m_Animations;
        private NpcShelfNetwork m_Network;
        private Phase m_Phase;
        private After m_After;
        private float m_Time;
        private bool m_IsWatching;
        private int m_Chain;

        private int m_Lane = -1;
        private float m_S;
        private Vector3 m_Position;
        private float m_Yaw;
        private float m_ShownYaw;

        private int m_StepIndex;
        private float m_RunTarget;
        private float m_ReplanTimer;

        private bool m_HasGoal;
        private NpcShelfNetwork.Goal m_Goal;
        private GoalInfo m_GoalInfo;
        private bool m_HasKill;
        private NpcKillClip m_Kill;
        private Vector2 m_PlayerAt;

        private NpcShelfMoveClip m_Clip;
        private Vector3 m_ClipStart;
        private Vector3 m_ClipCarry;
        private float m_ClipYaw;
        private Vector3 m_ClipEnd;
        private float m_RotateFrom;
        private int m_PendingLane = -1;
        private float m_PendingS;
        private string m_PlayingState;
        // Для снимка вида щупалец (GetTentacleSnapshot): растёт при каждой смене фазы и каждом новом клипе.
        private int m_PhaseSerial;
        private bool m_IsActive;

        // Только что кончился клип со сдвигом корня или поворотом (бот перескочил туда, где корень; см. TickClip): бег после него -
        // смешиванием (PlayRunAfterClip), а картинку на время смешивания выправляет вид по TryGetRootSettle.
        private bool m_SettleRoot;

        // Последний конец клипа со сдвигом корня: кадр, состояние клипа, его сдвиг и поворот корня, где корень в начале следующего клипа.
        private int m_RootSettleFrame = -1;
        private int m_RootSettleFromHash;
        private Vector3 m_RootSettleMove;
        private float m_RootSettleTurn;
        private Vector3 m_RootSettleWanted;

        private readonly Collider[] m_Overlaps = new Collider[64];
        private readonly Dictionary<Collider, bool> m_IsPickup = new();
        // Сносы лежащего игрока (x - вдоль прохода, y - поперёк), от меньшего к большему, и порядок мест - один раз при создании.
        private readonly List<Vector2> m_KillSlides = new();
        private readonly List<KillCandidate> m_KillCandidates = new();
        // Путь головы на снос в текущем поиске: 0 - не проверен, 1 - свободен, 2 - занят.
        private byte[] m_SlidePath;
        private float m_HangTime;
        // Висит: отказов подряд, которые сила не лечит; отказов при прыжке через силу.
        private int m_HangHopeless;
        private int m_HangRefusals;
        // Последний отказ поиска - из тех, что прыжок через силу не лечит.
        private bool m_RefusalHopeless;
        // Линии, с которых прыжка нет при месте игрока m_UselessPlayerAt (BuildGoals их пропускает).
        private readonly HashSet<int> m_UselessLanes = new();
        private Vector3 m_UselessPlayerAt;
        private bool m_IsForcedPounce;
        private int m_ChosenIndex;
        private Vector3 m_WindTarget;                              // быстрая охота: место, выбранное при замахе (на взлёте - запасное)
        private float m_WindKillYaw;
        private Vector3 m_WindStrikeOffset;
        private readonly RaycastHit[] m_SlideHits = new RaycastHit[16];
        // Поиск места по кадрам.
        private bool m_PlanActive;
        private bool m_PlanForce;
        private PlanFrame m_PlanFrame;
        private Vector3 m_PlanPlayer;
        private int m_PlanFrameNumber;
        private int m_PlanCursor;
        private PlanReason m_PlanReason;
        private Collider m_PlanRoomObstacle;
        private bool m_PlanRoomBlocked;
        // В этом поиске было место, где место игрока свободно, а мешают только её коробки (прыжок через силу это лечит).
        private bool m_PlanForceable;
        private bool m_PlanFar;
        private bool m_PlanHasForced;
        // Чистое место с поворотом-волчком (запасное, пока ищется место с другим поворотом).
        private bool m_PlanHasSpin;
        private int m_PlanSpinIndex;
        private int m_PlanSpinLeft;
        private KillPlace m_PlanSpinPlace;
        private float m_PlanForcedOverlap;
        private int m_PlanForcedIndex;
        private KillPlace m_PlanForcedPlace;
        private int m_PlanForcedTried;
        private int m_PlanPending = -1;
        private KillPlace m_PlanPendingPlace;
        // Цена поиска места (мс; для проверки 87): наибольшая за кадр, сумма, кадров с поиском; сколько раз буфер коллайдеров был полон.
        private float m_PlanCostMax;
        private double m_PlanCostSum;
        private int m_PlanCostFrames;
        private int m_PlanCostFrame = -1;
        private float m_PlanCostFrameMs;
        private int m_OverlapFull;
        // Вызовов поиска за кадр: сейчас и наибольшее (для проверки 87).
        private int m_PlanCalls;
        private int m_PlanCallsMax;
        // Для проверки 87 (только в редакторе): за поиск в этом кадре - такты процессора своего потока (время, когда поток стоял,
        // в них не входит), сборки мусора внутри поиска, рост кучи Mono в вызовах без сборки; за всё время - сколько вызовов
        // вырастили кучу и наибольший рост. m_PlanClock* - значения в начале текущего вызова.
        private ulong m_PlanCostFrameCycles;
        private int m_PlanCostFrameGc;
        private long m_PlanCostFrameAlloc;
        private int m_PlanAllocCalls;
        private long m_PlanAllocMax;
        private ulong m_PlanClockCycles;
        private int m_PlanClockGc;
        private long m_PlanClockHeap;
        // Ожидаемая цена (мс) следующего шага поиска - проверки места и замера захода: по прежним шагам.
        private float m_PlanUnitMs = 0.02f;
        private float m_PlanMeasureMs = 0.1f;
        private Transform m_PlayerBody;
        private float m_PounceCheckTimer;
        private float m_PounceCooldownLeft;
        private Vector3 m_PounceFrom;
        private Vector3 m_PounceAim;
        private Vector3 m_PounceTarget;
        private float m_PounceKillYaw;
        // Куда она смотрела на взлёте: от этого до поворота убийства - за весь полёт.
        private float m_PounceYawFrom;
        private Vector3 m_PounceStrikeOffset;
        // Сдвиг корня скелета от бота при ударе (клип полёта): модель сначала остаётся с ним (KillRootCarry).
        private Vector3 m_PounceRootCarry;
        private bool m_IsPounceWindUp;
        private Collider m_PounceStand;
        private Collider m_PounceObstacle;
        private string m_PounceRefusal;
        // Доля клипа полёта в последнем кадре полёта (для сдвига корня в убийстве).
        private float m_FlightClipT;
        // Подтягивание к игроку после приземления (быстрая охота): откуда и куда место убийства, сдвиг корня скелета от бота.
        private bool m_IsLandSlide;
        private Vector3 m_SlideFrom;
        private Vector3 m_SlideTo;
        private Vector3 m_SlideRootOffset;
        // Поворот убийства до подтягивания (за подтягивание - плавно к выбранному, не больше Kill Turn Max).
        private float m_SlideYawFrom;
        // Скорость игрока по полу - где он будет к концу подтягивания.
        private Vector3 m_PlayerVelocity;
        private Vector3 m_PlayerPrevious;
        private bool m_HasPlayerPrevious;

        public NpcShelfHuntState(Settings settings)
        {
            m_Settings = settings ?? new Settings();
            BuildKillSlides();
        }

        /// <summary>Убийство после прыжка: где был игрок, когда она приземлилась, относительно места убийства (его сносит оттуда).</summary>
        public Vector3 KillSlideOffset => m_Phase == Phase.Killed ? m_PounceStrikeOffset : Vector3.zero;

        /// <summary>
        /// Убийство после прыжка: насколько корень скелета при ударе был сдвинут от бота (клип полёта, Root Start -> Root Move). Бот
        /// встаёт на место убийства, а видимое тело так не прыгает: модель отдаёт этот сдвиг, пока аниматор переходит в убийство.
        /// </summary>
        public Vector3 KillRootCarry => m_Phase == Phase.Killed ? m_PounceRootCarry : Vector3.zero;

        /// <summary>Снос - с какой (X) по какую (Y) секунду убийства.</summary>
        public Vector2 KillSlideSeconds => m_Settings.KillSlideSeconds;

        public override NpcStateId Id => NpcStateId.ShelfHunt;

        /// <summary>Бот на охоте висит в углу.</summary>
        public bool IsInCorner => m_Phase == Phase.Corner;

        /// <summary>Бот бежит к игроку или ждёт его (вышел из угла).</summary>
        public bool HasLeftCorner => m_Phase != Phase.Corner;

        /// <summary>Отсчёт в углу начался (Watch).</summary>
        public bool IsWatching => m_IsWatching;

        /// <summary>Линия верха, на которой бот сейчас (-1 - в углу или на полу).</summary>
        public int Lane => m_Lane;

        /// <summary>Бот в прыжке на игрока.</summary>
        public bool IsPouncing => m_Phase == Phase.Pounce;

        /// <summary>Начать отсчёт в углу: Corner Seconds или пока игрок не посмотрит.</summary>
        public void Watch()
        {
            if (!m_IsWatching)
            {
                m_IsWatching = true;
                m_Time = 0f;
            }
        }

        public override void Enter(NpcBlackboard blackboard)
        {
            m_Blackboard = blackboard;
            m_Animations = blackboard.Definition != null ? blackboard.Definition.AnimationProfile as INpcShelfHuntAnimations : null;

            if (m_Animations == null)
            {
                Debug.LogWarning($"[NPC] '{blackboard.Self.name}': в профиле анимаций нет охоты поверху (INpcShelfHuntAnimations) - " +
                                 "бот стоит на месте.", blackboard.Self);
            }

            // Бот вне NavMesh: агент выключен, позу на точке контроллер вернёт на место бота, а не к агенту.
            if (blackboard.Agent != null)
            {
                NpcNavigation.Halt(blackboard.Agent);
                blackboard.Agent.enabled = false;
            }

            m_Network ??= new NpcShelfNetwork(m_Settings.Lanes, m_Settings.EndMargin, m_Settings.MinLeap, m_Settings.MaxLeap, SampleStep);

            if (m_Settings.Model != null && m_Animations != null)
            {
                m_Settings.Model.localScale = Vector3.one * m_Animations.HuntScale;
            }

            m_HasKill = m_Animations != null && m_Animations.TryChooseShelfKill(out m_Kill, out m_PlayerAt);
            m_IsWatching = false;
            m_Lane = -1;
            m_HasGoal = false;
            m_Path.Clear();
            m_PlayingState = null;
            m_PounceCheckTimer = 0f;
            m_PounceCooldownLeft = 0f;
            m_PounceRefusal = null;
            m_IsPounceWindUp = false;
            m_IsLandSlide = false;
            m_IsForcedPounce = false;
            m_PlayerVelocity = Vector3.zero;
            m_HasPlayerPrevious = false;
            m_HangTime = 0f;
            m_HangHopeless = 0;
            m_HangRefusals = 0;
            m_UselessLanes.Clear();
            m_PlanActive = false;
            m_PlanPending = -1;
            m_IsPickup.Clear();
            var player = blackboard.PlayerTransform;
            var body = player != null ? player.GetComponentInParent<CharacterController>() : null;
            m_PlayerBody = body != null ? body.transform : player;
            WarnIfPounceImpossible(blackboard.Self);

            var corner = m_Settings.Corner;
            m_Position = corner != null ? corner.position : blackboard.Self.position;
            m_Yaw = corner != null ? corner.eulerAngles.y : blackboard.Self.eulerAngles.y;
            m_ShownYaw = m_Yaw;
            Apply();

            if (m_Animations != null)
            {
                PlayNow(m_Animations.CornerLoop);
            }

            m_IsActive = true;
            SetPhase(Phase.Corner);
            ApplyTempo();
            blackboard.Controller.LogDebug($"охота поверху: в углу; линий {m_Network.LaneCount}, перелётов {m_Network.LeapCount}" +
                                           (m_HasKill ? $", убийство '{m_Kill.AnimatorState}'" : ", убийства нет"));
        }

        public override void Exit(NpcBlackboard blackboard)
        {
            m_IsActive = false;
            m_IsWatching = false;
            blackboard.Controller.StopActionLoops();

            if (m_Settings.FastHunt && m_Settings.Animator != null)
            {
                m_Settings.Animator.speed = 1f;
            }
        }

        public override NpcStateId? Tick(NpcBlackboard blackboard, float deltaTime)
        {
            if (m_Animations == null || m_Phase == Phase.Killed)
            {
                return null;
            }

            m_Chain = 0;
            TrackPlayerVelocity(deltaTime);
            // Быстрая охота: время хода - в темпе фазы (как аниматор); полёт, ожидание на верху и откат прыжка - в настоящем времени.
            float dt = deltaTime * PhaseTempo();
            m_Time += m_Phase == Phase.Pounce && !m_IsPounceWindUp ? deltaTime : dt;
            m_PounceCooldownLeft -= deltaTime;

            switch (m_Phase)
            {
                case Phase.Corner:
                    TickCorner();
                    break;
                case Phase.Clip:
                    TickClip();
                    break;
                case Phase.Run:
                    TickRun(dt);
                    break;
                case Phase.Rotate:
                    TickRotate();
                    break;
                case Phase.Hang:
                    TickHang(deltaTime);
                    break;
                case Phase.Pounce:
                    TickPounce(deltaTime);
                    break;
            }

            if (m_Phase != Phase.Rotate && m_Phase != Phase.Killed)
            {
                m_ShownYaw = Mathf.MoveTowardsAngle(m_ShownYaw, m_Yaw, TurnSpeed * dt);
            }

            if (m_Phase != Phase.Killed)
            {
                Apply();
            }

            ApplyTempo();
            return null;
        }

        /// <summary>Темп хода (бег, переходы, повороты): быстрая охота - Tempo, иначе 1.</summary>
        private float MoveTempo => m_Settings.FastHunt ? Mathf.Max(1f, m_Settings.Tempo) : 1f;

        /// <summary>
        /// Темп нынешней фазы - секунд охоты и клипа за секунду: 1 - быстрая охота выключена, угол, убийство, подтягивание, отскок при
        /// промахе; замах - за Pounce Start Seconds; полёт - Pounce Flight Tempo; остальное - Tempo.
        /// </summary>
        private float PhaseTempo()
        {
            if (!m_Settings.FastHunt || m_Animations == null)
            {
                return 1f;
            }

            switch (m_Phase)
            {
                case Phase.Corner:
                case Phase.Killed:
                    return 1f;
                case Phase.Pounce:
                    if (m_IsPounceWindUp)
                    {
                        var start = m_Animations.PounceStart;
                        return m_Settings.PounceStartSeconds > 0f && start.Duration > 0f ? start.Duration / m_Settings.PounceStartSeconds : MoveTempo;
                    }

                    return m_IsLandSlide ? 1f : Mathf.Max(0.1f, m_Settings.PounceFlightTempo);
                case Phase.Clip:
                    return m_Clip.IsSet && m_Animations.PounceMiss.IsSet && m_Clip.Clip == m_Animations.PounceMiss.Clip ? 1f : MoveTempo;
                default:
                    return MoveTempo;
            }
        }

        /// <summary>Быстрая охота: скорость аниматора - темп фазы (выключена - аниматор не трогается).</summary>
        private void ApplyTempo()
        {
            var animator = m_Settings.Animator;

            if (!m_Settings.FastHunt || animator == null)
            {
                return;
            }

            float tempo = PhaseTempo();

            if (animator.speed != tempo)
            {
                animator.speed = tempo;
            }
        }

        // ---------------------------------------------------------------- угол

        private void TickCorner()
        {
            if (!m_IsWatching || m_Blackboard.PlayerTransform == null)
            {
                m_Time = 0f;
                return;
            }

            bool isSeen = m_Time >= m_Settings.CornerMinSeconds && m_Settings.PlayerLooks != null && m_Settings.PlayerLooks.IsMet;

            if (m_Time < m_Settings.CornerSeconds && !isSeen)
            {
                return;
            }

            m_Blackboard.Controller.LogDebug(isSeen ? $"игрок посмотрел через {m_Time:F2} с - выходит из угла"
                : $"{m_Time:F2} с в углу - выходит");

            var exit = m_Animations.CornerExit;
            var end = m_Position + Quaternion.Euler(0f, m_Yaw, 0f) * exit.RootMove;

            // Выходит на ближайшую линию верха.
            if (m_Network.TryFindNearest(end, out int lane, out float s))
            {
                m_PendingLane = lane;
                m_PendingS = s;
                end = m_Network.Point(lane, s);
            }

            // Выход - со смешиванием из петли (петля могла дойти до любого кадра).
            BeginClip(exit, m_Yaw, m_Position, end, After.Land, ExitFadeSeconds);
        }

        // ---------------------------------------------------------------- клипы со сдвигом

        /// <summary>
        /// Клип со сдвигом: бот (объект) стоит в start (повёрнут на yaw), корень скелета идёт по клипу, а остаток до end
        /// бот проходит сам за время клипа. В конце бот в end, повёрнут на yaw + Turn клипа.
        /// </summary>
        private void BeginClip(NpcShelfMoveClip clip, float yaw, Vector3 rootStart, Vector3 end, After after,
            float fadeSeconds = FadeSeconds)
        {
            var rotation = Quaternion.Euler(0f, yaw, 0f);
            m_Clip = clip;
            m_ClipYaw = yaw;
            m_ClipStart = rootStart - rotation * clip.RootStart;
            m_ClipEnd = end;
            m_ClipCarry = end - (m_ClipStart + rotation * clip.RootMove);
            m_Yaw = yaw;
            m_Position = m_ClipStart;
            m_After = after;

            // Клип со сдвигом всегда с начала: тот же клип ещё играет - сразу с кадра 0.
            if (m_PlayingState == clip.AnimatorState)
            {
                PlayNow(clip);
            }
            else
            {
                CrossFade(clip, fadeSeconds);
            }

            SetPhase(Phase.Clip);
        }

        private void TickClip()
        {
            float duration = Mathf.Max(0.01f, m_Clip.Duration);
            float t = Mathf.Clamp01(m_Time / duration);
            m_Position = m_ClipStart + m_ClipCarry * Mathf.SmoothStep(0f, 1f, t);

            if (t < 1f)
            {
                return;
            }

            // Конец клипа: бот там, где корень, следующий клип - с кадра 0 (поза его конца - начало бега).
            m_Position = m_ClipEnd;
            m_Yaw = Mathf.Repeat(m_ClipYaw + m_Clip.Turn, 360f);
            m_ShownYaw = m_Yaw;

            // Клип со сдвигом корня (или поворотом): бот только что перешёл на этот сдвиг, а поза конца клипа, от которой смешивается
            // следующий клип, несёт его ещё раз (после Pounce_Climb - на 3,5 м над стеллажом). Следующий клип всё равно смешивается
            // (позы концов и начал клипов не совпадают), а вид на время смешивания ставит корень скелета туда, где его ждёт охота
            // (TryGetRootSettle). Логика охоты (m_Position) от этого не зависит.
            var ended = m_Clip;
            m_SettleRoot = HasRootShift(ended);
            Continue(m_After);
            m_SettleRoot = false;

            if (HasRootShift(ended))
            {
                m_RootSettleFrame = Time.frameCount;
                m_RootSettleFromHash = Animator.StringToHash(ended.AnimatorState);
                m_RootSettleMove = ended.RootMove;
                m_RootSettleTurn = ended.Turn;
                // Тут же начался другой клип (m_Time с нуля): корень в его начале - RootStart, иначе - у бота.
                m_RootSettleWanted = m_Phase == Phase.Clip && m_Time <= 0f ? m_Clip.RootStart : Vector3.zero;
            }
        }

        /// <summary>
        /// Снимок охоты для вида щупалец продавщицы: фаза, клип и его время, линия и бег, следующий шаг на другую линию.
        /// Только чтение: охота от вызова не меняется, память не выделяется.
        /// </summary>
        public void GetTentacleSnapshot(ref NpcShelfHuntSnapshot snapshot)
        {
            snapshot.Active = m_IsActive;
            snapshot.Phase = m_IsActive ? (NpcShelfHuntSnapshot.HuntPhase)((int)m_Phase + 1) : NpcShelfHuntSnapshot.HuntPhase.None;
            snapshot.PhaseSerial = m_PhaseSerial;
            snapshot.Time = m_Time;
            snapshot.Tempo = PhaseTempo();
            snapshot.MoveTempo = MoveTempo;
            snapshot.Stance = m_Settings.FastHunt && m_Phase == Phase.Hang;
            snapshot.Clip = ClipKindOf(m_Clip);
            snapshot.ClipDuration = m_Clip.IsSet ? m_Clip.Duration : 0f;
            snapshot.ClipStart = m_ClipStart;
            snapshot.ClipEnd = m_ClipEnd;
            snapshot.ClipYaw = m_ClipYaw;
            snapshot.ClipRootStart = m_Clip.RootStart;
            snapshot.ClipRootMove = m_Clip.RootMove;
            snapshot.ClipTurn = m_Clip.Turn;
            snapshot.Lane = m_Lane;
            snapshot.S = m_S;
            snapshot.RunTarget = m_RunTarget;
            snapshot.RunSpeed = m_Animations != null ? Mathf.Max(0.1f, m_Animations.Run.Speed) : 0.1f;
            snapshot.Position = m_Position;
            snapshot.Yaw = m_Yaw;
            snapshot.ShownYaw = m_ShownYaw;
            snapshot.PendingLane = m_PendingLane;
            snapshot.PendingS = m_PendingS;
            snapshot.Network = m_Network;
            snapshot.HasNextLeap = false;
            snapshot.SetLeapTurns(m_Animations, m_Settings.StepMax);

            // Следующий шаг на другую линию: сразу за текущим бегом (шаги бега до него - только этот).
            for (int i = m_StepIndex; i < m_Path.Count; i++)
            {
                var step = m_Path[i];

                if (step.Kind == NpcShelfNetwork.StepKind.Run)
                {
                    continue;
                }

                snapshot.HasNextLeap = true;
                snapshot.NextLeapFromLane = step.Lane;
                snapshot.NextLeapFromS = step.S;
                snapshot.NextLeapToLane = step.ToLane;
                snapshot.NextLeapToS = step.ToS;
                break;
            }
        }

        private NpcShelfHuntSnapshot.ClipKind ClipKindOf(NpcShelfMoveClip clip)
        {
            if (!clip.IsSet || m_Animations == null)
            {
                return NpcShelfHuntSnapshot.ClipKind.None;
            }

            var c = clip.Clip;
            if (c == m_Animations.Pull.Clip) return NpcShelfHuntSnapshot.ClipKind.Pull;
            if (c == m_Animations.AisleCross.Clip) return NpcShelfHuntSnapshot.ClipKind.AisleCross;
            if (c == m_Animations.AisleCrossWide.Clip) return NpcShelfHuntSnapshot.ClipKind.AisleCrossWide;
            if (c == m_Animations.TurnLeft.Clip) return NpcShelfHuntSnapshot.ClipKind.TurnLeft;
            if (c == m_Animations.TurnRight.Clip) return NpcShelfHuntSnapshot.ClipKind.TurnRight;
            if (c == m_Animations.HangIn.Clip) return NpcShelfHuntSnapshot.ClipKind.HangIn;
            if (c == m_Animations.HangLoop.Clip) return NpcShelfHuntSnapshot.ClipKind.HangLoop;
            if (c == m_Animations.HangOut.Clip) return NpcShelfHuntSnapshot.ClipKind.HangOut;
            if (c == m_Animations.CornerLoop.Clip) return NpcShelfHuntSnapshot.ClipKind.CornerLoop;
            if (c == m_Animations.CornerExit.Clip) return NpcShelfHuntSnapshot.ClipKind.CornerExit;
            if (c == m_Animations.PounceStart.Clip) return NpcShelfHuntSnapshot.ClipKind.PounceStart;
            if (c == m_Animations.PounceAir.Clip) return NpcShelfHuntSnapshot.ClipKind.PounceAir;
            if (c == m_Animations.PounceMiss.Clip) return NpcShelfHuntSnapshot.ClipKind.PounceMiss;
            if (c == m_Animations.PounceClimb.Clip) return NpcShelfHuntSnapshot.ClipKind.PounceClimb;
            return NpcShelfHuntSnapshot.ClipKind.Other;
        }

        /// <summary>
        /// Последний конец клипа со сдвигом корня: кадр (Time.frameCount), состояние клипа в аниматоре, его сдвиг корня (м, от бота) и поворот (°),
        /// где корень должен быть в начале следующего клипа (от бота). Пока аниматор смешивает конец этого клипа со следующим, поза конца
        /// несёт сдвиг и поворот ещё раз - вид ставит корень скелета на место (доля - по ходу перехода аниматора). False - такого конца ещё не было.
        /// </summary>
        public bool TryGetRootSettle(out int frame, out int fromStateHash, out Vector3 rootMove, out float turn, out Vector3 wantedRoot)
        {
            frame = m_RootSettleFrame;
            fromStateHash = m_RootSettleFromHash;
            rootMove = m_RootSettleMove;
            turn = m_RootSettleTurn;
            wantedRoot = m_RootSettleWanted;
            return m_RootSettleFrame >= 0;
        }

        // Бег после конца клипа: после клипа со сдвигом корня - смешиванием (картинку выправляет вид; замер 24.12: и после подъёма
        // Pounce_Climb таз в начале бега повёрнут на 20° от конца клипа), после остальных - сразу, как раньше.
        private void PlayRunAfterClip()
        {
            if (m_SettleRoot)
            {
                CrossFade(m_Animations.Run);
                return;
            }

            PlayNow(m_Animations.Run);
        }

        private static bool HasRootShift(NpcShelfMoveClip clip)
        {
            return clip.RootMove.sqrMagnitude > 0.000001f || Mathf.Abs(clip.Turn) > 0.01f;
        }

        private void Continue(After after)
        {
            if (++m_Chain > MaxChain)
            {
                // Защита от зацикливания: дальше - в следующем кадре.
                EnterRunIdle();
                return;
            }

            switch (after)
            {
                case After.Land:
                    if (m_PendingLane >= 0)
                    {
                        m_Lane = m_PendingLane;
                        m_S = m_PendingS;
                        m_PendingLane = -1;
                    }

                    m_Position = m_Network.Point(m_Lane, m_S);
                    PlayRunAfterClip();
                    Replan();
                    break;
                case After.Replan:
                    PlayRunAfterClip();
                    Replan();
                    break;
                case After.Hang:
                    // Висит, не тянется: держит конец Hang In (Hang Loop - Edge_Hang_Reach, рука к игроку - не играет).
                    HoldHang();
                    SetPhase(Phase.Hang);
                    m_ReplanTimer = m_Settings.ReplanSeconds;
                    m_HangTime = 0f;
                    m_HangHopeless = 0;
                    m_HangRefusals = 0;
                    break;
                case After.Goal:
                    ArriveAtGoal();
                    break;
                case After.Climb:
                    StartClimb();
                    break;
                default:
                    StartStep();
                    break;
            }
        }

        // ---------------------------------------------------------------- путь

        private void Replan()
        {
            m_ReplanTimer = m_Settings.ReplanSeconds;

            if (m_Lane < 0 || !BuildGoals())
            {
                EnterRunIdle();
                return;
            }

            if (!m_Network.TryPlan(m_Lane, m_S, m_Goals, Mathf.Max(0.1f, m_Animations.Run.Speed), LeapSeconds, m_Path, out int goal))
            {
                EnterRunIdle();
                return;
            }

            m_HasGoal = true;
            m_Goal = m_Goals[goal];
            m_GoalInfo = m_GoalInfos[goal];
            m_StepIndex = 0;
            StartStep();
        }

        private bool BuildGoals()
        {
            m_Goals.Clear();
            m_GoalInfos.Clear();
            var player = m_Blackboard.PlayerTransform;

            if (player == null)
            {
                return false;
            }

            var position = player.position;

            if (m_UselessLanes.Count > 0 && (position - m_UselessPlayerAt).sqrMagnitude > UselessPlayerMove * UselessPlayerMove)
            {
                m_UselessLanes.Clear();
            }

            for (int lane = 0; lane < m_Network.LaneCount; lane++)
            {
                // С этой линии при этом месте игрока прыжка нет (MarkLaneUseless).
                if (m_UselessLanes.Contains(lane))
                {
                    continue;
                }

                float distance = m_Network.Distance(lane, position, out float s);
                var point = m_Network.Point(lane, s);
                var direction = m_Network.Direction(lane);
                var right = new Vector3(direction.z, 0f, -direction.x);
                var offset = position - point;
                offset.y = 0f;
                float sign = Vector3.Dot(offset, right) >= 0f ? 1f : -1f;
                bool isBelow = position.y < point.y - MinDrop;

                // Прыгать - с точки линии над игроком (прыжок проверяется и по дороге, TickRun).
                if (m_HasKill && isBelow && distance <= m_Settings.PounceMaxDistance)
                {
                    m_Goals.Add(new NpcShelfNetwork.Goal { Lane = lane, S = s, ExtraCost = 0f });
                    m_GoalInfos.Add(new GoalInfo { Kind = GoalKind.Pounce, Sign = sign });
                }

                m_Goals.Add(new NpcShelfNetwork.Goal { Lane = lane, S = s, ExtraCost = HangPenalty + distance * 3f });
                m_GoalInfos.Add(new GoalInfo { Kind = GoalKind.Hang, Sign = sign });
            }

            // Бесполезны все линии - отметки забываются, всё сначала (ждать без конца нельзя, идти некуда).
            if (m_Goals.Count == 0 && m_UselessLanes.Count > 0)
            {
                m_UselessLanes.Clear();
                return BuildGoals();
            }

            return m_Goals.Count > 0;
        }

        private float LeapSeconds(float distance)
        {
            if (distance <= m_Settings.StepMax)
            {
                return distance / Mathf.Max(0.1f, m_Animations.Pull.Speed);
            }

            return LeapClip(distance).Duration;
        }

        private NpcShelfMoveClip LeapClip(float distance)
        {
            var cross = m_Animations.AisleCross;
            var wide = m_Animations.AisleCrossWide;

            if (!wide.IsSet)
            {
                return cross;
            }

            if (!cross.IsSet)
            {
                return wide;
            }

            float crossError = Mathf.Abs(distance - (cross.RootMove - cross.RootStart).magnitude);
            float wideError = Mathf.Abs(distance - (wide.RootMove - wide.RootStart).magnitude);
            return crossError <= wideError ? cross : wide;
        }

        private void StartStep()
        {
            if (++m_Chain > MaxChain)
            {
                EnterRunIdle();
                return;
            }

            if (m_StepIndex >= m_Path.Count)
            {
                ArriveAtGoal();
                return;
            }

            var step = m_Path[m_StepIndex];

            if (step.Kind == NpcShelfNetwork.StepKind.Run)
            {
                float delta = step.S - m_S;

                // Короткий сдвиг перед перелётом - не разворачиваясь: перелёт начнётся с этого места (разницу добирает
                // его смещение), без разворота ради нескольких сантиметров.
                if (Mathf.Abs(delta) < 0.05f || (Mathf.Abs(delta) <= ShortShift && m_StepIndex + 1 < m_Path.Count))
                {
                    m_StepIndex++;
                    StartStep();
                    return;
                }

                if (!Face(YawOf(m_Network.Direction(m_Lane) * Mathf.Sign(delta)), After.Step))
                {
                    return;
                }

                m_RunTarget = step.S;
                EnterRun();
                return;
            }

            var from = m_Network.Point(m_Lane, m_S);
            var to = m_Network.Point(step.ToLane, step.ToS);
            var leap = to - from;
            leap.y = 0f;
            m_PendingLane = step.ToLane;
            m_PendingS = step.ToS;

            // Короткий шаг на соседнюю линию - подтягиванием, куда бы бот ни смотрел.
            if (leap.magnitude <= m_Settings.StepMax || !LeapClip(leap.magnitude).IsSet)
            {
                m_StepIndex++;
                BeginClip(m_Animations.Pull, m_Yaw, from, to, After.Land);
                return;
            }

            // Перелёт - вправо от бота: сначала повернуться так, чтобы другая линия была справа.
            float yaw = YawOf(new Vector3(-leap.z, 0f, leap.x));

            if (!Face(yaw, After.Step))
            {
                return;
            }

            m_StepIndex++;
            var clip = LeapClip(leap.magnitude);
            m_Blackboard.Controller.LogDebug($"перелёт {leap.magnitude:F2} м '{clip.AnimatorState}' на линию {step.ToLane}");
            BeginClip(clip, yaw, from, to, After.Land);
        }

        private void ArriveAtGoal()
        {
            if (!m_HasGoal)
            {
                EnterRunIdle();
                return;
            }

            // Над игроком: прыгает, если можно; нельзя (нет места под убийство, дуга занята) - ждёт, свесившись.
            if (m_GoalInfo.Kind == GoalKind.Pounce && TryPounce())
            {
                return;
            }

            if (m_Settings.FastHunt)
            {
                BeginWait();
                return;
            }

            float yaw = YawOf(m_Network.Direction(m_Goal.Lane) * m_GoalInfo.Sign);

            if (!Face(yaw, After.Goal))
            {
                return;
            }

            m_Blackboard.Controller.LogDebug($"прыгнуть нельзя - свесилась на линии {m_Lane}");
            BeginClip(m_Animations.HangIn, yaw, m_Position, m_Position, After.Hang);
        }

        /// <summary>
        /// Быстрая охота: прыгнуть нельзя - не свешивается, а ждёт здесь же на верху стеллажа в стойке щупалец, лицом к игроку (фаза Hang
        /// без клипа; тело ведёт вид щупалец). Прыжок - как только станет можно (TickHang).
        /// </summary>
        private void BeginWait()
        {
            FacePlayer();
            CrossFade(m_Animations.Run);
            SetPhase(Phase.Hang);
            m_ReplanTimer = m_Settings.ReplanSeconds;
            m_HangTime = 0f;
            m_HangHopeless = 0;
            m_HangRefusals = 0;
            m_Blackboard.Controller.LogDebug($"прыгнуть нельзя - ждёт на верху линии {m_Lane}");
        }

        /// <summary>Повернуться лицом к игроку (по горизонтали).</summary>
        private void FacePlayer()
        {
            var player = m_Blackboard.PlayerTransform;

            if (player == null)
            {
                return;
            }

            var direction = Flat(player.position - m_Position);

            if (direction.sqrMagnitude > 0.01f)
            {
                m_Yaw = YawOf(direction);
            }
        }

        // ---------------------------------------------------------------- бег и повороты

        /// <summary>
        /// Повернуться к yaw. True - уже смотрит туда (до SkidDegrees - доворачивается на ходу); false - начат поворот,
        /// после него - after.
        /// </summary>
        private bool Face(float yaw, After after)
        {
            float delta = Mathf.DeltaAngle(m_Yaw, yaw);

            if (Mathf.Abs(delta) <= SkidDegrees)
            {
                m_Yaw = yaw;
                return true;
            }

            var turn = delta < 0f ? m_Animations.TurnLeft : m_Animations.TurnRight;

            if (Mathf.Abs(delta) <= TurnMaxDegrees && turn.IsSet)
            {
                // Поворот на краю: бот остаётся на линии в той же точке.
                BeginClip(turn, m_Yaw, m_Position, m_Position, after);
                return false;
            }

            m_RotateFrom = m_ShownYaw;
            m_Yaw = yaw;
            m_After = after;
            CrossFade(m_Animations.Pull);
            SetPhase(Phase.Rotate);
            return false;
        }

        private void TickRotate()
        {
            float t = Mathf.Clamp01(m_Time / PivotSeconds);
            m_ShownYaw = Mathf.LerpAngle(m_RotateFrom, m_Yaw, Mathf.SmoothStep(0f, 1f, t));

            if (t >= 1f)
            {
                m_ShownYaw = m_Yaw;
                Continue(m_After);
            }
        }

        private void EnterRun()
        {
            if (m_Phase != Phase.Run)
            {
                CrossFade(m_Animations.Run);
                SetPhase(Phase.Run);
            }
        }

        /// <summary>Идти некуда (или защита от зацикливания): бег на месте до следующего пересчёта.</summary>
        private void EnterRunIdle()
        {
            m_RunTarget = m_S;
            m_HasGoal = false;
            m_Path.Clear();
            EnterRun();
        }

        private void TickRun(float deltaTime)
        {
            if (m_Lane >= 0)
            {
                m_S = Mathf.MoveTowards(m_S, m_RunTarget, Mathf.Max(0.1f, m_Animations.Run.Speed) * deltaTime);
                m_Position = m_Network.Point(m_Lane, m_S);
            }

            // Прыжок - как только можно, и по дороге к точке над игроком.
            if (m_HasGoal && m_GoalInfo.Kind == GoalKind.Pounce && CheckPounce(deltaTime))
            {
                return;
            }

            m_ReplanTimer -= deltaTime;

            if (m_ReplanTimer <= 0f)
            {
                Replan();
                return;
            }

            if (m_Path.Count > 0 && Mathf.Abs(m_S - m_RunTarget) < 0.001f)
            {
                m_StepIndex++;
                StartStep();
            }
        }

        // ---------------------------------------------------------------- ждёт, свесившись

        private void TickHang(float deltaTime)
        {
            if (m_Settings.FastHunt)
            {
                FacePlayer();
            }
            else
            {
                HoldHang();
            }

            // Висит над игроком Kill Force Seconds, а чистого места нет - прыгает всё равно (место головы игрока - свободно всегда).
            m_HangTime += deltaTime;
            bool force = m_Settings.KillForceSeconds > 0f && m_HangTime >= m_Settings.KillForceSeconds;

            if (CheckPounce(deltaTime, force))
            {
                return;
            }

            if ((m_HangHopeless >= UselessRefusals && m_HangTime >= UselessMinHangSeconds)
                || (force && (m_HangRefusals >= UselessRefusals || m_HangTime >= m_Settings.KillForceSeconds + UselessExtraSeconds)))
            {
                MarkLaneUseless();
            }

            m_ReplanTimer -= deltaTime;

            if (m_ReplanTimer > 0f)
            {
                return;
            }

            m_ReplanTimer = m_Settings.ReplanSeconds;
            int lane = m_Lane;
            float s = m_S;
            float sign = m_GoalInfo.Sign;

            if (!BuildGoals() || !m_Network.TryPlan(m_Lane, m_S, m_Goals, Mathf.Max(0.1f, m_Animations.Run.Speed), LeapSeconds,
                    m_Path, out int goal))
            {
                return;
            }

            var best = m_Goals[goal];
            var info = m_GoalInfos[goal];
            bool isHere = best.Lane == lane && Mathf.Abs(best.S - s) <= HangKeepDistance
                          && (m_Settings.FastHunt || Mathf.Approximately(info.Sign, sign));

            // Лучшая цель здесь же - висит дальше (прыжок, когда станет можно, - CheckPounce).
            if (isHere)
            {
                return;
            }

            m_HasGoal = true;
            m_Goal = best;
            m_GoalInfo = info;

            // Быстрая охота: не висит - сразу дальше по верху.
            if (m_Settings.FastHunt)
            {
                Replan();
                return;
            }

            BeginClip(m_Animations.HangOut, m_Yaw, m_Position, m_Position, After.Replan);
        }

        /// <summary>
        /// С этой линии прыжка нет: при нынешнем месте игрока она не цель (BuildGoals), путь - сразу заново. Отсчёт висения - с
        /// начала: если другой цели нет, висит здесь и пробует снова.
        /// </summary>
        private void MarkLaneUseless()
        {
            var player = m_Blackboard.PlayerTransform;

            if (m_UselessLanes.Count == 0 && player != null)
            {
                m_UselessPlayerAt = player.position;
            }

            m_UselessLanes.Add(m_Lane);
            m_Blackboard.Controller.LogDebug($"с линии {m_Lane} прыжка нет ({m_PounceRefusal ?? "-"}) - ищет другую");
            m_HangTime = 0f;
            m_HangHopeless = 0;
            m_HangRefusals = 0;
            m_ReplanTimer = 0f;
        }

        /// <summary>Висит, не тянется: держит Hang In у конца (за концом клипа контроллер переходит в Edge_Hang_Reach).</summary>
        private void HoldHang()
        {
            var animator = m_Settings.Animator;
            var hangIn = m_Animations.HangIn;

            if (animator == null || !hangIn.IsSet || !animator.isActiveAndEnabled)
            {
                return;
            }

            var info = animator.GetCurrentAnimatorStateInfo(0);

            if (animator.IsInTransition(0) || !info.IsName(hangIn.AnimatorState) || info.normalizedTime >= HangHoldTime)
            {
                m_PlayingState = hangIn.AnimatorState;
                animator.Play(hangIn.AnimatorState, 0, HangHoldTime);
            }
        }

        // ---------------------------------------------------------------- прыжок на игрока

        private NpcShelfMoveClip FlightClip => m_Animations.PounceAir.IsSet ? m_Animations.PounceAir : m_Animations.AisleCross;

        /// <summary>
        /// Самый долгий полёт (с), при котором «точно допрыгнет»: игрок, убегая весь полёт со скоростью playerSpeed, уходит от
        /// места удара не дальше, чем догоняет магнит (homingSpeed, не дальше homingMaxOffset), плюс доля HitMargin от hitRadius.
        /// </summary>
        public static float LongestPounceFlight(float playerSpeed, float homingSpeed, float homingMaxOffset, float hitRadius)
        {
            float reach = Mathf.Max(0f, hitRadius) * HitMargin;

            if (playerSpeed <= 0f)
            {
                return float.PositiveInfinity;
            }

            // Пока магнит не на пределе, игрок уходит от него на (playerSpeed - homingSpeed) * t.
            if (playerSpeed > homingSpeed)
            {
                float time = reach / (playerSpeed - homingSpeed);

                if (homingSpeed <= 0f || time * homingSpeed <= homingMaxOffset)
                {
                    return time;
                }
            }

            // Магнит на пределе: игрок уходит на playerSpeed * t - homingMaxOffset.
            return (reach + Mathf.Max(0f, homingMaxOffset)) / playerSpeed;
        }

        /// <summary>Настройки прыжка таковы, что он невозможен никогда, - предупреждение в консоль (с самым долгим возможным полётом).</summary>
        private void WarnIfPounceImpossible(UnityEngine.Object context)
        {
            float speed = PlayerSpeed();
            float longest = LongestPounceFlight(speed, m_Settings.PounceHomingSpeed, m_Settings.PounceHomingMaxOffset, m_Settings.PounceHitRadius);

            if (m_Settings.PounceFlightSeconds > longest)
            {
                Debug.LogWarning($"[NPC] {context.name}: прыжок на игрока невозможен - полёт {m_Settings.PounceFlightSeconds:F2} с, а при беге " +
                                 $"игрока {speed:F1} м/с, магните {m_Settings.PounceHomingSpeed:F1} м/с до {m_Settings.PounceHomingMaxOffset:F2} м " +
                                 $"и попадании {m_Settings.PounceHitRadius:F2} м полёт должен быть не дольше {longest:F2} с.", context);
            }
        }

        /// <summary>
        /// Поиск места под прыжок идёт по кадрам (StepPlan): пока идёт - каждый кадр с того места, где остановился; кончился ничем -
        /// следующий через PounceCheckSeconds. force - через силу (висит над игроком Kill Force Seconds). True - прыжок начат.
        /// </summary>
        private bool CheckPounce(float deltaTime, bool force = false)
        {
            // Быстрая охота: проверка каждый кадр (поиск сам не дороже Plan Budget Ms за кадр).
            if (!m_PlanActive && !m_Settings.FastHunt)
            {
                m_PounceCheckTimer -= deltaTime;

                if (m_PounceCheckTimer > 0f)
                {
                    return false;
                }

                m_PounceCheckTimer = PounceCheckSeconds;
            }

            return TryPounce(force);
        }

        /// <summary>
        /// Прыжок с того места, где бот (на линии верха): место нашлось - начат. Поиск места - шаг за кадр (StepPlan). force - через
        /// силу: чистого места нет - туда, где её коробки меньше всего заходят в преграды. True - прыжок начат.
        /// </summary>
        private bool TryPounce(bool force = false)
        {
            if (!m_HasKill || m_Lane < 0 || m_PounceCooldownLeft > 0f || m_PlayerBody == null)
            {
                return false;
            }

            if (!StepPlan(force, out var target, out float killYaw, out var strikeOffset, out string refusal))
            {
                // Полный поиск кончился отказом (refusal есть) - счёт для MarkLaneUseless.
                if (refusal != null && m_Phase == Phase.Hang)
                {
                    m_HangHopeless = m_RefusalHopeless ? m_HangHopeless + 1 : 0;

                    if (force)
                    {
                        m_HangRefusals++;
                    }
                }

                if (refusal != null && refusal != m_PounceRefusal)
                {
                    m_PounceRefusal = refusal;
                    m_Blackboard.Controller.LogDebug($"прыгнуть нельзя: {refusal}");
                }

                return false;
            }

            m_PounceRefusal = null;
            LogForced(strikeOffset);
            BeginPounce(target, killYaw, strikeOffset);
            return true;
        }

        // Прыжок через силу - в журнал (после поиска: Debug.Log в редакторе сам стоит около 1 мс).
        private void LogForced(Vector3 strikeOffset)
        {
            if (m_IsForcedPounce)
            {
                m_Blackboard.Controller.LogDebug($"чистого места нет - прыгает через силу: её коробки заходят в преграды на " +
                                                 $"{m_PlanForcedOverlap * 100f:F0} %, снос {strikeOffset.magnitude:F2} м");
            }
        }

        // Где ищется место: она (From), пол под игроком - место удара (Floor), проход - от неё к игроку (Along) и поперёк (Across).
        private struct PlanFrame
        {
            public Vector3 From;
            public Vector3 Floor;
            public Vector3 Along;
            public Vector3 Across;
        }

        // Место лежащего игрока: снос (индекс в m_KillSlides), поворот убийства - вдоль прохода (0), против (1), поперёк (2, 3),
        // и отклонение от него (индекс в KillTurnSteps).
        private struct KillCandidate
        {
            public int Slide;
            public int Direction;
            public int Turn;
        }

        // Найденное место: корень бота в кадре 0 убийства, поворот убийства, место удара (где игрок) от места лежащего игрока.
        private struct KillPlace
        {
            public Vector3 Root;
            public float Yaw;
            public Vector3 Offset;
        }

        private enum Fit
        {
            None,
            Clean,
            Forced,
        }

        // Почему нельзя (для журнала бота): последнее, на чём отпали места, у которых место под убийство было.
        private enum PlanReason
        {
            NoRoom,
            Arc,
            SlideBody,
        }

        /// <summary>
        /// «Точно допрыгнет» - то, что не зависит от места лежащего игрока: игрок внизу не дальше Pounce Max Distance; даже если весь
        /// полёт он бежит от места удара со своей наибольшей скоростью, магнит (Homing Speed, Homing Max Offset) догоняет его до
        /// Pounce Hit Radius; место удара - где игрок сейчас, под ним пол. refusal - почему нельзя (для журнала бота).
        /// </summary>
        private bool TryMakeFrame(out PlanFrame frame, out string refusal)
        {
            frame = default;
            m_RefusalHopeless = true;
            var from = m_Position;
            var player = m_PlayerBody.position;
            float drop = from.y - player.y;

            if (drop < MinDrop || drop > m_Settings.PounceMaxDrop)
            {
                refusal = $"игрок ниже на {drop:F2} м (можно {MinDrop:F1}-{m_Settings.PounceMaxDrop:F1})";
                return false;
            }

            float distance = Flat(player - from).magnitude;

            if (distance > m_Settings.PounceMaxDistance)
            {
                refusal = $"игрок в {distance:F2} м - дальше {m_Settings.PounceMaxDistance:F1} м";
                return false;
            }

            // Худший случай полёта: игрок со своей наибольшей скоростью уходит от места удара куда угодно, магнит гонится за ним
            // (не быстрее Homing Speed, не дальше Homing Max Offset). Что не догнал - должно уложиться в Pounce Hit Radius.
            float flight = Mathf.Max(0.05f, m_Settings.PounceFlightSeconds);
            float longest = LongestPounceFlight(PlayerSpeed(), m_Settings.PounceHomingSpeed, m_Settings.PounceHomingMaxOffset,
                m_Settings.PounceHitRadius);

            if (flight > longest)
            {
                refusal = $"полёт {flight:F2} с дольше {longest:F2} с - игрок уйдёт от магнита (настройки прыжка)";
                return false;
            }

            // Место удара - где игрок сейчас: при любом его движении за полёт магнит доводит удар до него.
            if (!NavMesh.SamplePosition(player, out var floor, 1f, NavMesh.AllAreas))
            {
                refusal = "под игроком нет пола (NavMesh)";
                return false;
            }

            // Верх, с которого прыгает: о него дуга в начале не проверяется (она с него сходит).
            m_PounceStand = Physics.Raycast(from + Vector3.up * 0.3f, Vector3.down, out var stand, 1f, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore) ? stand.collider : null;

            var jump = Flat(floor.position - from);
            var along = m_Network.Direction(m_Lane);
            along *= Vector3.Dot(along, jump) >= 0f ? 1f : -1f;
            frame.From = from;
            frame.Floor = floor.position;
            frame.Along = along;
            frame.Across = new Vector3(along.z, 0f, -along.x);
            refusal = null;
            m_RefusalHopeless = false;
            return true;
        }

        /// <summary>
        /// Шаг поиска места: за кадр не дольше Plan Budget Ms (хотя бы одно место). Места - от меньшего сноса лежащего игрока к
        /// большему, на каждом сносе сначала без поворота, сначала вдоль прохода; первое чистое - выбрано (наименьший снос). Игрок
        /// или она сдвинулись больше Plan Restart Distance - поиск заново. Через силу (force): чистого нет - то, где её коробки
        /// меньше всего заходят в преграды (место головы игрока, дуга и снос её тела - свободны всегда). Нашлось не в том кадре,
        /// где поиск начат, - проверяется ещё раз там, где игрок сейчас. True - место есть; false и refusal - поиск кончился ничем;
        /// false без refusal - ещё ищет. target - корень бота в кадре 0 убийства, killYaw - поворот бота в убийстве, strikeOffset -
        /// место удара (где игрок) от места лежащего игрока.
        /// </summary>
        private bool StepPlan(bool force, out Vector3 target, out float killYaw, out Vector3 strikeOffset, out string refusal)
        {
            target = default;
            killYaw = 0f;
            strikeOffset = default;
            refusal = null;
            long started = StartPlanClock();

            try
            {
                float restart = PlanRestartDistance * PlanRestartDistance;

                if (m_PlanActive && (force != m_PlanForce || (m_PlayerBody.position - m_PlanPlayer).sqrMagnitude > restart
                                     || (m_Position - m_PlanFrame.From).sqrMagnitude > restart))
                {
                    m_PlanActive = false;
                }

                if (!m_PlanActive)
                {
                    if (!TryMakeFrame(out m_PlanFrame, out refusal))
                    {
                        return false;
                    }

                    m_PlanActive = true;
                    m_PlanForce = force;
                    m_PlanPlayer = m_PlayerBody.position;
                    m_PlanFrameNumber = Time.frameCount;
                    m_PlanCursor = 0;
                    m_PlanReason = PlanReason.NoRoom;
                    m_PlanRoomObstacle = null;
                    m_PlanRoomBlocked = false;
                    m_PlanForceable = false;
                    m_PlanFar = false;
                    m_PlanHasForced = false;
                    m_PlanHasSpin = false;
                    m_PlanForcedOverlap = float.MaxValue;
                    m_PlanForcedTried = 0;
                    m_PlanPending = -1;
                    Array.Clear(m_SlidePath, 0, m_SlidePath.Length);
                }

                // Бюджет - на кадр: что уже потратили в этом кадре другие вызовы поиска, в счёт.
                float spentBefore = m_PlanCostFrame == Time.frameCount ? m_PlanCostFrameMs : 0f;
                int tested = 0;

                while (m_PlanCursor < m_KillCandidates.Count || m_PlanPending >= 0)
                {
                    // Хотя бы один шаг за кадр; дальше - только если и следующий (по цене прежних) уложится в бюджет.
                    float next = m_PlanPending >= 0 ? m_PlanMeasureMs : m_PlanUnitMs;

                    if ((tested > 0 || spentBefore > 0f) && spentBefore + ElapsedMs(started) + next > PlanBudgetMs)
                    {
                        return false;
                    }

                    tested++;

                    // Замер захода, отложенный с прошлого кадра.
                    if (m_PlanPending >= 0)
                    {
                        long measureStarted = System.Diagnostics.Stopwatch.GetTimestamp();
                        MeasureForced(m_PlanPending, m_PlanPendingPlace);
                        m_PlanMeasureMs = NextStepCost(m_PlanMeasureMs, measureStarted);
                        m_PlanPending = -1;
                        continue;
                    }

                    int index = m_PlanCursor++;
                    long stepStarted = System.Diagnostics.Stopwatch.GetTimestamp();
                    var fit = TestCandidate(index, m_PlanFrame, m_PlanForce && !m_PlanHasSpin && m_PlanForcedTried < ForceMaxCandidates, true,
                        out var place);
                    m_PlanUnitMs = NextStepCost(m_PlanUnitMs, stepStarted);

                    if (fit == Fit.Clean)
                    {
                        if (!IsSpin(place.Yaw, m_PlanFrame))
                        {
                            return Choose(index, false, place, out target, out killYaw, out strikeOffset, out refusal);
                        }

                        if (!m_PlanHasSpin)
                        {
                            m_PlanHasSpin = true;
                            m_PlanSpinIndex = index;
                            m_PlanSpinPlace = place;
                            m_PlanSpinLeft = SpinSearchCandidates;
                        }
                    }

                    // Место без волчка за Spin Search Candidates мест не нашлось - прыгает с поворотом-волчком.
                    if (m_PlanHasSpin && --m_PlanSpinLeft <= 0)
                    {
                        return Choose(m_PlanSpinIndex, false, m_PlanSpinPlace, out target, out killYaw, out strikeOffset, out refusal);
                    }

                    if (fit == Fit.Forced)
                    {
                        m_PlanForcedTried++;

                        // Замер захода - десятки проверок коробками: не укладывается в этот кадр - в следующем.
                        if (spentBefore + ElapsedMs(started) + m_PlanMeasureMs > PlanBudgetMs)
                        {
                            m_PlanPending = index;
                            m_PlanPendingPlace = place;
                            return false;
                        }

                        long measureStarted = System.Diagnostics.Stopwatch.GetTimestamp();
                        MeasureForced(index, place);
                        m_PlanMeasureMs = NextStepCost(m_PlanMeasureMs, measureStarted);
                    }
                }

                // Все места проверены.
                m_PlanActive = false;

                if (m_PlanHasSpin)
                {
                    return Choose(m_PlanSpinIndex, false, m_PlanSpinPlace, out target, out killYaw, out strikeOffset, out refusal);
                }

                // Журнал «через силу» - после поиска (LogForced), не в счёт его цены.
                if (m_PlanHasForced && Choose(m_PlanForcedIndex, true, m_PlanForcedPlace, out target, out killYaw, out strikeOffset,
                        out refusal))
                {
                    return true;
                }

                refusal ??= PlanRefusal();
                return false;
            }
            finally
            {
                AddPlanCost(started);
            }
        }

        // Почему поиск кончился ничем.
        private string PlanRefusal()
        {
            // Дугу, её тело при сносе и её коробки в месте убийства лечит прыжок через силу; место самого игрока и дальность - нет.
            m_RefusalHopeless = m_PlanReason != PlanReason.Arc && m_PlanReason != PlanReason.SlideBody && !m_PlanForceable;

            switch (m_PlanReason)
            {
                case PlanReason.Arc:
                    return "на дуге прыжка преграда";
                case PlanReason.SlideBody:
                    return "при сносе её тело входит в преграду";
            }

            if (m_PlanFar && !m_PlanRoomBlocked)
            {
                return $"место бота в убийстве дальше {m_Settings.PounceMaxDistance:F1} м";
            }

            return m_PlanRoomObstacle != null ? $"нет места лежащему игроку (мешает {m_PlanRoomObstacle.name})" : "нет места лежащему игроку";
        }

        // Место нашлось: поиск начат не в этом кадре - то же место (снос, поворот) проверяется ещё раз там, где игрок сейчас.
        private bool Choose(int index, bool forced, KillPlace place, out Vector3 target, out float killYaw, out Vector3 strikeOffset,
            out string refusal)
        {
            m_PlanActive = false;
            target = default;
            killYaw = 0f;
            strikeOffset = default;
            refusal = null;

            if (m_PlanFrameNumber != Time.frameCount && !Recheck(index, forced, out place, out refusal))
            {
                return false;
            }

            m_ChosenIndex = index;
            m_IsForcedPounce = forced;
            target = place.Root;
            killYaw = place.Yaw;
            strikeOffset = place.Offset;
            return true;
        }

        // Поворот убийства killYaw дальше Pounce Spin Degrees от того, куда она будет смотреть на взлёте (после замаха - к месту удара).
        private bool IsSpin(float killYaw, PlanFrame frame)
        {
            float from = m_Animations.PounceStart.IsSet && !m_IsPounceWindUp
                ? ClipYaw(m_Animations.PounceStart, frame.Floor - frame.From)
                : m_ShownYaw;
            return Mathf.Abs(Mathf.DeltaAngle(from, killYaw)) > PounceSpinDegrees;
        }

        /// <summary>Место index (снос, поворот) - ещё раз, там, где игрок и она сейчас. forced - её коробкам можно заходить в преграды.</summary>
        private bool Recheck(int index, bool forced, out KillPlace place, out string refusal)
        {
            place = default;

            if (!TryMakeFrame(out var frame, out refusal))
            {
                return false;
            }

            if (TestCandidate(index, frame, forced, false, out place) == Fit.None)
            {
                m_RefusalHopeless = false;
                refusal = "выбранное место там, где игрок сейчас, уже не подходит";
                return false;
            }

            return true;
        }

        /// <summary>
        /// Одно место лежащего игрока (index) при frame. Сначала дешёвое: расстояние, путь головы (в поиске - раз на снос), пол;
        /// потом коробки, дуга, снос её тела. Clean - всё свободно; Forced - всё, кроме её коробок Kill Room (только если
        /// allowForced); None - нельзя. inPass - в поиске: путь головы запоминается на снос, причины отказа - для журнала.
        /// </summary>
        private Fit TestCandidate(int index, PlanFrame frame, bool allowForced, bool inPass, out KillPlace place)
        {
            place = default;
            var candidate = m_KillCandidates[index];
            var slide = m_KillSlides[candidate.Slide];
            var body = frame.Floor + frame.Along * slide.x + frame.Across * slide.y;
            var direction = candidate.Direction == 0 ? frame.Along
                : candidate.Direction == 1 ? -frame.Along
                : candidate.Direction == 2 ? frame.Across
                : -frame.Across;
            float yaw = YawOf(direction) + KillTurnSteps[candidate.Turn] * m_Settings.KillTurnMax;
            var rotation = Quaternion.Euler(0f, yaw, 0f);
            var root = body - rotation * new Vector3(m_PlayerAt.x, 0f, m_PlayerAt.y);

            // Корень дальше, чем можно, даже если пол найдётся в 0,5 м ближе.
            if (Flat(root - frame.From).magnitude > m_Settings.PounceMaxDistance + 0.5f)
            {
                m_PlanFar |= inPass;
                return Fit.None;
            }

            // Головой сквозь полку его не сносит.
            int path = inPass ? m_SlidePath[candidate.Slide] : 0;

            if (path == 0)
            {
                path = IsSlidePathClear(frame.Floor, body) ? 1 : 2;

                if (inPass)
                {
                    m_SlidePath[candidate.Slide] = (byte)path;
                }
            }

            if (path == 2)
            {
                return Fit.None;
            }

            if (!NavMesh.SamplePosition(root, out var rootFloor, 0.5f, NavMesh.AllAreas) || Mathf.Abs(rootFloor.position.y - frame.Floor.y) > 0.3f)
            {
                return Fit.None;
            }

            if (Flat(rootFloor.position - frame.From).magnitude > m_Settings.PounceMaxDistance)
            {
                m_PlanFar |= inPass;
                return Fit.None;
            }

            // Голова и путь камеры игрока - свободны всегда.
            if (!IsBoxClear(rootFloor.position, rotation, m_Settings.KillPlayerRoom))
            {
                NoteRoomBlocked(inPass);
                return Fit.None;
            }

            bool hasRoom = HasKillRoom(rootFloor.position, rotation);

            if (!hasRoom)
            {
                NoteRoomBlocked(inPass);
                m_PlanForceable |= inPass;

                if (!allowForced)
                {
                    return Fit.None;
                }
            }

            // Приземляется туда, где игрок стоит; дальше их обоих сносит до места убийства.
            var offset = frame.Floor - body;
            var landing = rootFloor.position + offset;

            if (!IsArcClear(frame.From, landing))
            {
                if (inPass && hasRoom)
                {
                    m_PlanReason = PlanReason.Arc;
                }

                return Fit.None;
            }

            if (!IsSlideBodyClear(landing, rootFloor.position))
            {
                if (inPass && hasRoom)
                {
                    m_PlanReason = PlanReason.SlideBody;
                }

                return Fit.None;
            }

            place = new KillPlace { Root = rootFloor.position, Yaw = yaw, Offset = offset };
            return hasRoom ? Fit.Clean : Fit.Forced;
        }

        // Места под убийство нет; что мешает - по первому такому месту (для журнала).
        private void NoteRoomBlocked(bool inPass)
        {
            if (!inPass)
            {
                return;
            }

            m_PlanRoomBlocked = true;

            if (m_PlanRoomObstacle == null)
            {
                m_PlanRoomObstacle = m_PounceObstacle;
            }
        }

        // Прыжок через силу: заход её коробок в преграды для места index; меньше прежнего - запоминается.
        private void MeasureForced(int index, KillPlace place)
        {
            float overlap = KillRoomOverlap(place.Root, Quaternion.Euler(0f, place.Yaw, 0f));

            if (overlap < m_PlanForcedOverlap)
            {
                m_PlanHasForced = true;
                m_PlanForcedOverlap = overlap;
                m_PlanForcedIndex = index;
                m_PlanForcedPlace = place;
            }
        }

        private static float ElapsedMs(long started)
        {
            return (float)((System.Diagnostics.Stopwatch.GetTimestamp() - started) * 1000.0 / System.Diagnostics.Stopwatch.Frequency);
        }

        // Цена следующего шага поиска - по прежним: дорогой шаг помнится и забывается постепенно.
        private static float NextStepCost(float expected, long started)
        {
            return Mathf.Max(ElapsedMs(started), expected * 0.95f, 0.002f);
        }

#if UNITY_EDITOR_WIN
        [System.Runtime.InteropServices.DllImport("kernel32.dll")]
        private static extern bool QueryThreadCycleTime(IntPtr threadHandle, out ulong cycleTime);

        [System.Runtime.InteropServices.DllImport("kernel32.dll")]
        private static extern IntPtr GetCurrentThread();
#endif

        // Такты процессора текущего потока (только редактор Windows, для проверки 87; иначе 0).
        private static ulong ThreadCycles()
        {
#if UNITY_EDITOR_WIN
            return QueryThreadCycleTime(GetCurrentThread(), out ulong cycles) ? cycles : 0UL;
#else
            return 0UL;
#endif
        }

        // Начало вызова поиска: время; в редакторе ещё такты потока, счёт сборок мусора и куча Mono (для проверки 87).
        private long StartPlanClock()
        {
#if UNITY_EDITOR
            m_PlanClockGc = GC.CollectionCount(0);
            m_PlanClockHeap = UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong();
            m_PlanClockCycles = ThreadCycles();
#endif
            return System.Diagnostics.Stopwatch.GetTimestamp();
        }

        // Цена поиска места за кадр - всех вызовов в этом кадре (бюджет и проверка 87).
        private void AddPlanCost(long started)
        {
            float ms = ElapsedMs(started);
            int frame = Time.frameCount;

            if (frame != m_PlanCostFrame)
            {
                m_PlanCostFrame = frame;
                m_PlanCostFrameMs = 0f;
                m_PlanCostFrames++;
                m_PlanCalls = 0;
                m_PlanCostFrameCycles = 0UL;
                m_PlanCostFrameGc = 0;
                m_PlanCostFrameAlloc = 0L;
            }

#if UNITY_EDITOR
            m_PlanCostFrameCycles += ThreadCycles() - m_PlanClockCycles;
            int collections = GC.CollectionCount(0) - m_PlanClockGc;
            m_PlanCostFrameGc += collections;

            if (collections == 0)
            {
                long grown = UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong() - m_PlanClockHeap;

                if (grown > 0L)
                {
                    m_PlanCostFrameAlloc += grown;
                    m_PlanAllocCalls++;
                    m_PlanAllocMax = Math.Max(m_PlanAllocMax, grown);
                }
            }
#endif

            m_PlanCalls++;
            m_PlanCallsMax = Mathf.Max(m_PlanCallsMax, m_PlanCalls);
            m_PlanCostFrameMs += ms;
            m_PlanCostSum += ms;
            m_PlanCostMax = Mathf.Max(m_PlanCostMax, m_PlanCostFrameMs);
        }

        // Сносы лежащего игрока - вдоль прохода до Kill Slide Max шагами Kill Slide Step, поперёк - Kill Shifts, от меньшего к
        // большему; порядок мест: снос, на нём поворот (сначала без), на нём направление (сначала вдоль). Один раз - при создании.
        private void BuildKillSlides()
        {
            int steps = Mathf.FloorToInt(Mathf.Max(0f, m_Settings.KillSlideMax) / KillSlideStep + 0.001f);

            for (int a = -steps; a <= steps; a++)
            {
                for (int i = 0; i < KillShifts.Length; i++)
                {
                    m_KillSlides.Add(new Vector2(a * KillSlideStep, KillShifts[i]));
                }
            }

            m_KillSlides.Sort(CompareSlides);
            m_SlidePath = new byte[m_KillSlides.Count];
            int turns = m_Settings.KillTurnMax > 0f ? KillTurnSteps.Length : 1;

            for (int slide = 0; slide < m_KillSlides.Count; slide++)
            {
                for (int turn = 0; turn < turns; turn++)
                {
                    for (int direction = 0; direction < 4; direction++)
                    {
                        m_KillCandidates.Add(new KillCandidate { Slide = slide, Direction = direction, Turn = turn });
                    }
                }
            }
        }

        // Меньший снос - раньше; при равном - меньше вдоль прохода, вперёд раньше назад, вправо раньше влево.
        private static int CompareSlides(Vector2 a, Vector2 b)
        {
            int order = a.sqrMagnitude.CompareTo(b.sqrMagnitude);

            if (order == 0)
            {
                order = Mathf.Abs(a.x).CompareTo(Mathf.Abs(b.x));
            }

            if (order == 0)
            {
                order = b.x.CompareTo(a.x);
            }

            return order != 0 ? order : b.y.CompareTo(a.y);
        }

        /// <summary>Путь головы игрока от места, где стоял (from), до места, где лежит (to), свободен.</summary>
        private bool IsSlidePathClear(Vector3 from, Vector3 to)
        {
            var delta = Flat(to - from);
            float length = delta.magnitude;

            if (length < 0.05f)
            {
                return true;
            }

            var center = (from + to) * 0.5f + Vector3.up * ((SlidePathBottom + SlidePathTop) * 0.5f);
            var halfExtents = new Vector3(SlidePathHalfWidth, (SlidePathTop - SlidePathBottom) * 0.5f, length * 0.5f);
            int count = Physics.OverlapBoxNonAlloc(center, halfExtents, m_Overlaps, Quaternion.LookRotation(delta / length),
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            return !HasObstacle(count, null);
        }

        /// <summary>Её тело (шар Pounce Body Radius, как в полёте) по пути сноса от места приземления до места убийства свободно.</summary>
        private bool IsSlideBodyClear(Vector3 landing, Vector3 root)
        {
            if (Flat(root - landing).magnitude < 0.05f)
            {
                return true;
            }

            float radius = m_Settings.PounceBodyRadius;
            var lift = Vector3.up * (radius + 0.1f);
            int count = Physics.OverlapCapsuleNonAlloc(landing + lift, root + lift, radius, m_Overlaps, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);
            return !HasObstacle(count, null);
        }

        /// <summary>Коробка box от корня root (по повороту rotation) ни во что не входит.</summary>
        private bool IsBoxClear(Vector3 root, Quaternion rotation, NpcKillRoomBox box)
        {
            int count = Physics.OverlapBoxNonAlloc(root + rotation * box.Center, box.HalfExtents, m_Overlaps, rotation,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            return !HasObstacle(count, null);
        }

        /// <summary>Какая доля её коробок места под убийство заходит в преграды (клетки 3 поперёк и по Overlap Cell Length в длину).</summary>
        private float KillRoomOverlap(Vector3 root, Quaternion rotation)
        {
            int cells = 0;
            int blocked = 0;
            var boxes = m_Settings.KillRoom;

            for (int b = 0; boxes != null && b < boxes.Count; b++)
            {
                var box = boxes[b];
                var half = box.HalfExtents;
                int alongCells = Mathf.Max(1, Mathf.CeilToInt(half.z * 2f / OverlapCellLength));
                var cellHalf = new Vector3(half.x / 3f, half.y, half.z / alongCells);

                for (int x = 0; x < 3; x++)
                {
                    for (int z = 0; z < alongCells; z++)
                    {
                        var local = box.Center + new Vector3(-half.x + cellHalf.x * (2 * x + 1), 0f, -half.z + cellHalf.z * (2 * z + 1));
                        int count = Physics.OverlapBoxNonAlloc(root + rotation * local, cellHalf, m_Overlaps, rotation,
                            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                        cells++;

                        if (HasObstacle(count, null))
                        {
                            blocked++;
                        }
                    }
                }
            }

            return cells > 0 ? blocked / (float)cells : 0f;
        }

        /// <summary>Место под убийство свободно: ни одна коробка Kill Room от корня бота в убийстве (root, по rotation) ни во что не входит.</summary>
        private bool HasKillRoom(Vector3 root, Quaternion rotation)
        {
            var boxes = m_Settings.KillRoom;

            for (int i = 0; boxes != null && i < boxes.Count; i++)
            {
                if (!IsBoxClear(root, rotation, boxes[i]))
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>Дуга полёта свободна: тело бота (шар Pounce Body Radius) в точках дуги ни во что не входит.</summary>
        private bool IsArcClear(Vector3 from, Vector3 to)
        {
            float radius = m_Settings.PounceBodyRadius;

            for (int i = 2; i <= ArcSamples; i++)
            {
                var point = ArcPoint(from, to, i / (float)ArcSamples) + Vector3.up * (radius + 0.1f);
                int count = Physics.OverlapSphereNonAlloc(point, radius, m_Overlaps, Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore);

                if (HasObstacle(count, i * 2 <= ArcSamples ? m_PounceStand : null))
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// Среди найденных коллайдеров есть преграда (не сам бот, не игрок, не подбираемый предмет и не ignored). Буфер полон -
        /// остальные коллайдеры могли не попасть (стена - лишняя): считается, что занято.
        /// </summary>
        private bool HasObstacle(int count, Collider ignored)
        {
            for (int i = 0; i < count; i++)
            {
                var other = m_Overlaps[i].transform;

                if (m_Overlaps[i] == ignored || other.IsChildOf(m_Blackboard.Self) || (m_PlayerBody != null && other.IsChildOf(m_PlayerBody))
                    || IsPickup(m_Overlaps[i]))
                {
                    continue;
                }

                m_PounceObstacle = m_Overlaps[i];
                return true;
            }

            if (count >= m_Overlaps.Length)
            {
                m_OverlapFull++;
                m_PounceObstacle = null;
                return true;
            }

            return false;
        }

        // Подбираемый предмет (букет на полке и т. п.) не мешает: убийство его сдвинет. Ответ запоминается для каждого коллайдера.
        private bool IsPickup(Collider collider)
        {
            if (!m_IsPickup.TryGetValue(collider, out bool isPickup))
            {
                isPickup = collider.GetComponentInParent<IPickupObject>() != null;
                m_IsPickup[collider] = isPickup;
            }

            return isPickup;
        }

        /// <summary>Точка дуги полёта (t 0..1): сначала больше от края (по горизонтали), вниз - всё быстрее; Pounce Arc Height - подскок.</summary>
        private Vector3 ArcPoint(Vector3 from, Vector3 to, float t)
        {
            float across = 1f - (1f - t) * (1f - t);
            var point = Vector3.Lerp(from, to, across);
            point.y = from.y + (to.y - from.y) * t * t + 4f * m_Settings.PounceArcHeight * t * (1f - t);
            return point;
        }

        /// <summary>Решила прыгнуть: есть замах (Pounce Start) - сначала он на верху, на взлёте всё проверяется заново; нет - сразу полёт.</summary>
        private void BeginPounce(Vector3 target, float killYaw, Vector3 strikeOffset)
        {
            m_HasGoal = false;
            m_Path.Clear();
            SetPhase(Phase.Pounce);
            m_WindTarget = target;
            m_WindKillYaw = killYaw;
            m_WindStrikeOffset = strikeOffset;

            if (!m_Animations.PounceStart.IsSet)
            {
                TakeOff(target, killYaw, strikeOffset);
                return;
            }

            m_IsPounceWindUp = true;
            m_Yaw = ClipYaw(m_Animations.PounceStart, target + strikeOffset - m_Position);
            PlayFromStart(m_Animations.PounceStart);
            m_Blackboard.Controller.LogDebug($"прыжок: замах '{m_Animations.PounceStart.AnimatorState}' {m_Animations.PounceStart.Duration:F2} с");
        }

        /// <summary>Взлёт: полёт к месту удара по дуге, место удара на лету магнитится к игроку (TickPounce).</summary>
        private void TakeOff(Vector3 target, float killYaw, Vector3 strikeOffset)
        {
            var flight = FlightClip;
            var landing = target + strikeOffset;
            float distance = Flat(landing - m_Position).magnitude;
            float drop = m_Position.y - landing.y;
            m_PounceFrom = m_Position;
            m_PounceAim = target;
            m_PounceTarget = target;
            m_PounceKillYaw = killYaw;
            m_PounceStrikeOffset = strikeOffset;
            m_IsPounceWindUp = false;
            m_IsLandSlide = false;
            m_Lane = -1;
            m_Time = 0f;
            m_Yaw = ClipYaw(flight, landing - m_Position);
            m_PounceYawFrom = m_ShownYaw;
            PlayFromStart(flight);
            m_Blackboard.Controller.LogDebug($"прыжок на игрока: {distance:F2} м, вниз {drop:F2} м, поворот убийства {killYaw:F0}°, " +
                                             $"снос {strikeOffset.magnitude:F2} м, клип '{flight.AnimatorState}'");
        }

        private void PlayFromStart(NpcShelfMoveClip clip)
        {
            if (m_PlayingState == clip.AnimatorState)
            {
                PlayNow(clip);
            }
            else
            {
                CrossFade(clip, 0.05f);
            }
        }

        private void TickPounce(float deltaTime)
        {
            if (m_IsPounceWindUp)
            {
                TickWindUp();
                return;
            }

            if (m_IsLandSlide)
            {
                TickLandSlide();
                return;
            }

            float flight = Mathf.Max(0.05f, m_Settings.PounceFlightSeconds);
            float t = Mathf.Clamp01(m_Time / flight);

            // «Немного магнитится»: место удара - к игроку, не быстрее Homing Speed и не дальше Homing Max Offset от исходного.
            if (m_PlayerBody != null)
            {
                var rotation = Quaternion.Euler(0f, m_PounceKillYaw, 0f);
                var wanted = m_PlayerBody.position - m_PounceStrikeOffset - rotation * new Vector3(m_PlayerAt.x, 0f, m_PlayerAt.y);
                wanted.y = m_PounceAim.y;
                var moved = Vector3.MoveTowards(m_PounceTarget, wanted, m_Settings.PounceHomingSpeed * deltaTime);
                m_PounceTarget = m_PounceAim + Vector3.ClampMagnitude(moved - m_PounceAim, m_Settings.PounceHomingMaxOffset);
            }

            // Поворот убийства - за весь полёт, плавно; к удару он уже есть (в кадре удара доворачивать нечего).
            m_Yaw = Mathf.LerpAngle(m_PounceYawFrom, m_PounceKillYaw, Mathf.SmoothStep(0f, 1f, t));
            m_ShownYaw = m_Yaw;

            // Корень скелета идёт по клипу (Root Start -> Root Move) - бот ставится так, чтобы корень был на дуге.
            var clip = FlightClip;
            float flightTempo = m_Settings.FastHunt ? Mathf.Max(0.1f, m_Settings.PounceFlightTempo) : 1f;
            float clipT = clip.Duration > 0f ? Mathf.Clamp01(m_Time * flightTempo / clip.Duration) : 1f;
            m_FlightClipT = clipT;
            var rootOffset = Quaternion.Euler(0f, m_ShownYaw, 0f) * Vector3.Lerp(clip.RootStart, clip.RootMove, clipT);
            m_Position = ArcPoint(m_PounceFrom, m_PounceTarget + m_PounceStrikeOffset, t) - rootOffset;

            if (t < 1f)
            {
                return;
            }

            var strike = m_PounceTarget + m_PounceStrikeOffset + Quaternion.Euler(0f, m_PounceKillYaw, 0f) * new Vector3(m_PlayerAt.x, 0f, m_PlayerAt.y);
            var offset = m_PlayerBody != null ? m_PlayerBody.position - strike : new Vector3(float.MaxValue, 0f, 0f);
            float miss = Flat(offset).magnitude;

            // Быстрая охота: игрок успел отойти - подтягивается к нему по полу (место - от места замаха, не дальше Land Slide Max), потом убийство.
            if (m_Settings.FastHunt && m_Settings.LandSlideSeconds > 0f && miss > 0.05f && Mathf.Abs(offset.y) <= HitHeightTolerance
                && TryBeginLandSlide(offset, miss))
            {
                return;
            }

            if (miss <= m_Settings.PounceHitRadius && Mathf.Abs(offset.y) <= HitHeightTolerance)
            {
                PounceKill(miss);
            }
            else
            {
                PounceMissed(miss);
            }
        }

        /// <summary>
        /// Быстрая охота, приземление мимо игрока. «Поймала» решается один раз, здесь: между ней и игроком нет стеллажа или стены (центральные
        /// лучи на двух высотах), место убийства - на отрезке от проверенного места замаха (m_PounceAim, само оно тоже) к тому месту, где игрок
        /// будет через Land Slide Seconds при нынешней скорости, не дальше Land Slide Max; в каждом месте - поворот убийства (не больше Kill Turn
        /// Max) и сдвиг вбок, как в планировщике: сначала то, где свободно всё место под убийство и коробка игрока, нет - то, где свободна
        /// коробка игрока, с наименьшим перекрытием места (как прыжок через силу). Берутся только места, откуда до предсказанного игрока не
        /// больше Land Rest Max. Нашлось - подтягивание (в конце - убийство), нет - false.
        /// </summary>
        private bool TryBeginLandSlide(Vector3 offset, float miss)
        {
            var landing = m_PounceTarget + m_PounceStrikeOffset;

            if (!IsLineToPlayerClear(landing, m_PlayerBody.position, out string block))
            {
                m_Blackboard.Controller.LogDebug($"прыжок: к игроку ({miss:F2} м) не подтянуться - между ними {block}");
                return false;
            }

            long clock = System.Diagnostics.Stopwatch.GetTimestamp();
            var predicted = PredictPlayer(m_Settings.LandSlideSeconds);
            bool found = false, full = false;
            var bestRoot = Vector3.zero;
            float bestOverlap = float.MaxValue, bestRest = 0f, bestAlong = 0f, bestYaw = m_PounceKillYaw, bestShift = 0f, nearestRest = float.MaxValue;
            int noFloor = 0, tooFar = 0, boxBlocked = 0, places = 0;
            string boxObstacle = null;

            // От дальнего (ближе к игроку) к месту замаха: первое со всем местом под убийство - сразу оно; иначе - наименьшее перекрытие.
            // Сначала простой поиск (без поворота и сдвига); ничего не нашёл - полный: в каждом месте поворот убийства (доли Kill Turn Max)
            // и сдвиг вбок от отрезка, как в планировщике (полный дороже 1 мс за кадр - только при отказе простого).
            bool wide = false;

            for (int pass = 0; pass < 2 && !found; pass++)
            {
                wide = pass == 1;

                for (int i = LandSlideSamples; i >= 0 && !full; i--)
                {
                    float along = i / (float)LandSlideSamples;

                    for (int k = 0; k < (wide ? KillTurnSteps.Length : 1) && !full; k++)
                    {
                        float yaw = m_PounceKillYaw + KillTurnSteps[k] * m_Settings.KillTurnMax;
                        var rotation = Quaternion.Euler(0f, yaw, 0f);
                        var strikeLocal = m_PounceStrikeOffset + rotation * new Vector3(m_PlayerAt.x, 0f, m_PlayerAt.y);
                        var wanted = predicted - strikeLocal;
                        wanted.y = m_PounceAim.y;
                        var line = Flat(wanted - m_PounceAim);
                        float lineLength = line.magnitude;
                        var step = lineLength > 1e-4f ? line * (Mathf.Min(lineLength, m_Settings.LandSlideMax) / lineLength) : Vector3.zero;
                        var side = lineLength > 1e-4f ? new Vector3(line.z, 0f, -line.x) / lineLength : Vector3.zero;

                        for (int j = 0; j < (wide ? KillShifts.Length : 1); j++)
                        {
                            // Простой поиск это место уже проверил.
                            if (wide && k == 0 && j == 0)
                            {
                                continue;
                            }

                            places++;
                            var root = m_PounceAim + step * along + side * KillShifts[j];

                            if (!NavMesh.SamplePosition(root, out var floor, 0.5f, NavMesh.AllAreas) || Mathf.Abs(floor.position.y - m_PounceAim.y) > 0.3f)
                            {
                                noFloor++;
                                continue;
                            }

                            float rest = Flat(predicted - (floor.position + strikeLocal)).magnitude;
                            nearestRest = Mathf.Min(nearestRest, rest);

                            if (rest > m_Settings.LandRestMax)
                            {
                                tooFar++;
                                continue;
                            }

                            if (!IsBoxClear(floor.position, rotation, m_Settings.KillPlayerRoom))
                            {
                                boxBlocked++;
                                boxObstacle = m_PounceObstacle != null ? ColliderName(m_PounceObstacle) : "тесно";
                                continue;
                            }

                            bool room = HasKillRoom(floor.position, rotation);
                            float overlap = room ? 0f : KillRoomOverlap(floor.position, rotation);

                            if (room || overlap < bestOverlap)
                            {
                                found = true;
                                full = room;
                                bestOverlap = overlap;
                                bestRoot = floor.position;
                                bestRest = rest;
                                bestAlong = step.magnitude * along;
                                bestYaw = yaw;
                                bestShift = KillShifts[j];
                            }

                            if (room)
                            {
                                break;
                            }
                        }
                    }
                }
            }

            float searchMs = (System.Diagnostics.Stopwatch.GetTimestamp() - clock) * 1000f / System.Diagnostics.Stopwatch.Frequency;

            float speed = m_PlayerVelocity.magnitude;

            if (!found)
            {
                m_Blackboard.Controller.LogDebug($"прыжок: подтянуться к игроку ({miss:F2} м, бежит {speed:F1} м/с) некуда - из {places} мест (поиск {searchMs:F2} мс): без пола {noFloor}, " +
                                                 $"до игрока через {m_Settings.LandSlideSeconds:F2} с дальше Land Rest Max {m_Settings.LandRestMax:F2} м - {tooFar} (ближе всего " +
                                                 $"{(nearestRest < float.MaxValue ? nearestRest.ToString("F2") : "-")} м), коробка игрока задевает - {boxBlocked}" +
                                                 (boxObstacle != null ? $" ({boxObstacle})" : ""));
                return false;
            }

            m_SlideFrom = m_PounceTarget;
            m_SlideTo = bestRoot;
            m_SlideRootOffset = m_PounceTarget + m_PounceStrikeOffset - m_Position;
            m_SlideYawFrom = m_PounceKillYaw;
            m_PounceKillYaw = bestYaw;
            m_IsLandSlide = true;
            m_Time = 0f;
            m_Blackboard.Controller.LogDebug($"прыжок: игрок в {miss:F2} м от точки удара (бежит {speed:F1} м/с) - поймала: место в {bestAlong:F2} м от места замаха " +
                                             $"(вбок {bestShift:F2} м, поворот {Mathf.DeltaAngle(m_SlideYawFrom, bestYaw):F1}°; {(wide ? "полный" : "простой")} поиск {searchMs:F2} мс, мест {places}) " +
                                             (full ? "(проход 1: место под убийство свободно)" : $"(проход 2: только коробка игрока, перекрытие места {bestOverlap:P0})") +
                                             $", остаток до игрока через {m_Settings.LandSlideSeconds:F2} с - {bestRest:F2} м; подтягивается на " +
                                             $"{Flat(m_SlideTo - m_SlideFrom).magnitude:F2} м");
            return true;
        }

        /// <summary>
        /// Между ней и игроком нет преграды: центральные лучи от неё к игроку на высотах Line Low / High Height от её пола ничего не пересекают -
        /// кроме её самой, игрока, подбираемых предметов и пола (поверхность нормалью вверх).
        /// </summary>
        private bool IsLineToPlayerClear(Vector3 from, Vector3 player, out string block)
        {
            block = null;
            var to = new Vector3(player.x, from.y, player.z);
            var move = to - from;
            float length = move.magnitude;

            if (length < 0.05f)
            {
                return true;
            }

            var direction = move / length;

            for (int k = 0; k < 2; k++)
            {
                float height = k == 0 ? LineLowHeight : LineHighHeight;
                int count = Physics.RaycastNonAlloc(from + Vector3.up * height, direction, m_SlideHits, length, Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore);

                for (int i = 0; i < count && i < m_SlideHits.Length; i++)
                {
                    var hit = m_SlideHits[i];
                    var other = hit.collider.transform;

                    if (hit.normal.y > FloorNormalY || other.IsChildOf(m_Blackboard.Self) || (m_PlayerBody != null && other.IsChildOf(m_PlayerBody))
                        || IsPickup(hit.collider))
                    {
                        continue;
                    }

                    block = $"{ColliderName(hit.collider)} (луч на {height:F1} м, в {hit.distance:F2} м от неё)";
                    return false;
                }
            }

            return true;
        }

        /// <summary>Где игрок будет через seconds при нынешней скорости (по полу; край NavMesh его останавливает).</summary>
        private Vector3 PredictPlayer(float seconds)
        {
            var now = m_PlayerBody.position;
            var predicted = now + m_PlayerVelocity * seconds;

            if (NavMesh.Raycast(now, predicted, out var edge, NavMesh.AllAreas))
            {
                predicted = new Vector3(edge.position.x, now.y, edge.position.z);
            }

            return predicted;
        }

        // Скорость игрока по полу (сглаженная); перенос (шаг больше TeleportStep за кадр) - не бег.
        private void TrackPlayerVelocity(float deltaTime)
        {
            if (m_PlayerBody == null || deltaTime <= 0f)
            {
                return;
            }

            var position = m_PlayerBody.position;

            if (m_HasPlayerPrevious)
            {
                var stepMove = Flat(position - m_PlayerPrevious);
                m_PlayerVelocity = stepMove.magnitude > TeleportStep
                    ? Vector3.zero
                    : Vector3.Lerp(m_PlayerVelocity, stepMove / deltaTime, 1f - Mathf.Exp(-deltaTime / PlayerVelocitySmoothing));
            }

            m_PlayerPrevious = position;
            m_HasPlayerPrevious = true;
        }

        // Для журнала: «родитель/коллайдер» - у коллайдеров магазина имена вроде «Collider (2)».
        private static string ColliderName(Collider collider)
        {
            var parent = collider.transform.parent;
            return parent != null ? $"{parent.name}/{collider.name}" : collider.name;
        }

        /// <summary>
        /// Быстрая охота, взлёт: место, выбранное при замахе, ещё годится - охота идёт, игрок не пойман и внизу (как при выборе места),
        /// у места есть пол, голова игрока, место под убийство, дуга и снос свободны.
        /// </summary>
        private bool IsWindPlaceGood(out string refusal)
        {
            refusal = null;

            if (!m_IsActive || !m_IsWatching)
            {
                refusal = "охота остановлена";
                return false;
            }

            if (m_PlayerBody == null || !m_PlayerBody.gameObject.activeInHierarchy || m_Blackboard.Controller.IsPlayerCaptured)
            {
                refusal = "игрока нет или он уже пойман";
                return false;
            }

            float drop = m_Position.y - m_PlayerBody.position.y;

            if (drop < MinDrop || drop > m_Settings.PounceMaxDrop)
            {
                refusal = $"игрок ниже на {drop:F2} м (можно {MinDrop:F1}-{m_Settings.PounceMaxDrop:F1})";
                return false;
            }

            var rotation = Quaternion.Euler(0f, m_WindKillYaw, 0f);

            if (!NavMesh.SamplePosition(m_WindTarget, out var floor, 0.5f, NavMesh.AllAreas) || Mathf.Abs(floor.position.y - m_WindTarget.y) > 0.3f)
            {
                refusal = "под местом нет пола";
                return false;
            }

            if (!IsBoxClear(m_WindTarget, rotation, m_Settings.KillPlayerRoom) || (!m_IsForcedPounce && !HasKillRoom(m_WindTarget, rotation)))
            {
                refusal = "нет места под убийство";
                return false;
            }

            var landing = m_WindTarget + m_WindStrikeOffset;

            if (!IsArcClear(m_Position, landing))
            {
                refusal = "на дуге преграда";
                return false;
            }

            if (!IsSlideBodyClear(landing, m_WindTarget))
            {
                refusal = "снос упирается в преграду";
                return false;
            }

            return true;
        }

        /// <summary>Подтягивание: место убийства плавно к игроку за Land Slide Seconds, тело - вместе с ним; в конце - убийство.</summary>
        private void TickLandSlide()
        {
            float t = Mathf.Clamp01(m_Time / Mathf.Max(0.02f, m_Settings.LandSlideSeconds));
            float s = Mathf.SmoothStep(0f, 1f, t);
            m_PounceTarget = Vector3.Lerp(m_SlideFrom, m_SlideTo, s);
            // Поворот к выбранному - вместе со сдвигом корня скелета.
            float turn = Mathf.DeltaAngle(m_SlideYawFrom, m_PounceKillYaw) * s;
            m_Yaw = m_SlideYawFrom + turn;
            m_ShownYaw = m_Yaw;
            m_Position = m_PounceTarget + m_PounceStrikeOffset - Quaternion.Euler(0f, turn, 0f) * m_SlideRootOffset;

            if (t < 1f)
            {
                return;
            }

            m_IsLandSlide = false;
            var strike = m_PounceTarget + m_PounceStrikeOffset + Quaternion.Euler(0f, m_PounceKillYaw, 0f) * new Vector3(m_PlayerAt.x, 0f, m_PlayerAt.y);
            float miss = m_PlayerBody != null ? Flat(m_PlayerBody.position - strike).magnitude : 0f;

            // «Поймала» решено в начале подтягивания: остаток добирает снос вида. Промах - только если между ней и игроком встал стеллаж или стена.
            if (m_PlayerBody != null && !IsLineToPlayerClear(m_PounceTarget + m_PounceStrikeOffset, m_PlayerBody.position, out string block))
            {
                m_Blackboard.Controller.LogDebug($"прыжок: после подтягивания между ней и игроком ({miss:F2} м) {block} - промах");
                PounceMissed(miss);
                return;
            }

            PounceKill(miss);
        }

        /// <summary>Замах на верху; на взлёте всё проверяется заново (игрок мог отойти): нельзя - остаётся наверху и охотится дальше.</summary>
        private void TickWindUp()
        {
            if (m_Time < m_Animations.PounceStart.Duration)
            {
                return;
            }

            long started = StartPlanClock();
            bool same = Recheck(m_ChosenIndex, m_IsForcedPounce, out var place, out string refusal);
            AddPlanCost(started);

            if (same)
            {
                TakeOff(place.Root, place.Yaw, place.Offset);
                return;
            }

            m_PlanActive = false;

            if (StepPlan(m_IsForcedPounce, out var target, out float killYaw, out var strikeOffset, out string again))
            {
                LogForced(strikeOffset);
                TakeOff(target, killYaw, strikeOffset);
                return;
            }

            m_PlanActive = false;
            refusal = again ?? refusal;

            // Быстрая охота: игрок успел отойти - прыжок всё равно на место замаха (если оно годится), после приземления подтянется.
            if (m_Settings.FastHunt)
            {
                if (IsWindPlaceGood(out string windRefusal))
                {
                    m_Blackboard.Controller.LogDebug($"на взлёте место там, где игрок сейчас, не подходит ({refusal}) - прыжок на место замаха");
                    TakeOff(m_WindTarget, m_WindKillYaw, m_WindStrikeOffset);
                    return;
                }

                refusal += $"; место замаха: {windRefusal}";
            }

            m_IsPounceWindUp = false;
            m_PounceCooldownLeft = m_Settings.PounceCooldown;
            m_Blackboard.Controller.LogDebug($"на взлёте прыгнуть нельзя: {refusal} - охотится дальше");
            PlayNow(m_Animations.Run);
            Replan();
        }

        /// <summary>Долетела: кадр 0 убийства - момент удара; вид игрока переезжает в кость глаз (Reach Pull Duration).</summary>
        private void PounceKill(float miss)
        {
            var flight = FlightClip;
            m_PounceRootCarry = Quaternion.Euler(0f, m_ShownYaw, 0f) * Vector3.Lerp(flight.RootStart, flight.RootMove, m_FlightClipT);
            m_Position = m_PounceTarget;
            m_Yaw = m_PounceKillYaw;
            m_ShownYaw = m_Yaw;
            Apply();
            SetPhase(Phase.Killed);
            ApplyTempo();
            m_Blackboard.Controller.LogDebug($"прыжок: попала ({miss:F2} м от точки удара) - убийство '{m_Kill.AnimatorState}'");
            m_Settings.KillStarting?.Invoke(m_Kill.AnimatorState);
            m_Blackboard.Controller.KillInReach();
        }

        /// <summary>Промах: на пол, потом сразу обратно на ближайший верх (по полу за игроком не гонится).</summary>
        private void PounceMissed(float miss)
        {
            m_Position = NavMesh.SamplePosition(m_PounceTarget, out var floor, 1f, NavMesh.AllAreas) ? floor.position : m_PounceTarget;
            m_PounceCooldownLeft = m_Settings.PounceCooldown;
            m_Blackboard.Controller.LogDebug($"прыжок: промах ({miss:F2} м от точки удара) - на пол и обратно на верх");
            var land = m_Animations.PounceMiss.IsSet ? m_Animations.PounceMiss : m_Animations.HangOut;
            BeginClip(land, m_Yaw, m_Position, m_Position, After.Climb);
        }

        /// <summary>С пола - на ближайший верх стеллажа, дальше охота как обычно.</summary>
        private void StartClimb()
        {
            if (!m_Network.TryFindNearest(m_Position, out int lane, out float s))
            {
                EnterRunIdle();
                return;
            }

            var to = m_Network.Point(lane, s);
            var climb = m_Animations.PounceClimb.IsSet ? m_Animations.PounceClimb : m_Animations.AisleCross;
            m_PendingLane = lane;
            m_PendingS = s;
            m_Blackboard.Controller.LogDebug($"с пола на верх: линия {lane}, клип '{climb.AnimatorState}'");
            BeginClip(climb, ClipYaw(climb, to - m_Position), m_Position, to, After.Land);
        }

        private float PlayerSpeed()
        {
            return m_Settings.PlayerSpeed != null ? Mathf.Max(0f, m_Settings.PlayerSpeed()) : 0f;
        }

        /// <summary>Поворот бота, при котором сдвиг корня в клипе (Root Move) идёт по direction; клип на месте - лицом по direction.</summary>
        private static float ClipYaw(NpcShelfMoveClip clip, Vector3 direction)
        {
            var move = Flat(clip.RootMove - clip.RootStart);
            return move.sqrMagnitude > 0.01f ? Mathf.Repeat(YawOf(direction) - YawOf(move), 360f) : YawOf(direction);
        }

        private static Vector3 Flat(Vector3 vector)
        {
            vector.y = 0f;
            return vector;
        }

        // ---------------------------------------------------------------- общее

        private void SetPhase(Phase phase)
        {
            m_Phase = phase;
            m_Time = 0f;
            m_PhaseSerial++;
        }

        private void Apply()
        {
            m_Blackboard.Self.SetPositionAndRotation(m_Position, Quaternion.Euler(0f, m_ShownYaw, 0f));
        }

        private void CrossFade(NpcShelfMoveClip clip, float fade = FadeSeconds)
        {
            var animator = m_Settings.Animator;

            if (animator == null || !clip.IsSet || !animator.isActiveAndEnabled)
            {
                return;
            }

            if (m_PlayingState == clip.AnimatorState)
            {
                return;
            }

            m_PlayingState = clip.AnimatorState;
            animator.CrossFadeInFixedTime(clip.AnimatorState, fade, 0, 0f);
            PlaySound(clip);
        }

        private void PlayNow(NpcShelfMoveClip clip)
        {
            var animator = m_Settings.Animator;

            if (animator == null || !clip.IsSet || !animator.isActiveAndEnabled)
            {
                return;
            }

            // Тот же зацикленный клип просто продолжается (бег после клипа бега) - его звук не начинается заново.
            bool isContinuing = m_PlayingState == clip.AnimatorState && clip.Clip.isLooping;
            m_PlayingState = clip.AnimatorState;
            animator.Play(clip.AnimatorState, 0, 0f);

            if (!isContinuing)
            {
                PlaySound(clip);
            }
        }

        // Звук клипа - по имени его состояния. Зацикленный звук прошлого клипа (бег, тяга) стихает вместе с ним, даже если у
        // нового звук разовый или его нет.
        private void PlaySound(NpcShelfMoveClip clip)
        {
            m_Blackboard.Controller.StopActionLoops();
            m_Blackboard.Controller.PlayActionSound(clip.AnimatorState);
        }

        private static float YawOf(Vector3 direction)
        {
            direction.y = 0f;
            return direction.sqrMagnitude > 0.000001f ? Quaternion.LookRotation(direction).eulerAngles.y : 0f;
        }
    }
}
