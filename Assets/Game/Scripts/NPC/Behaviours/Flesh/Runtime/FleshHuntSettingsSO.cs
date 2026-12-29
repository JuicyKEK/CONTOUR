using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.Flesh
{
    /// <summary>
    /// Числа погони Flesh_3 в гигантском морозильнике (FleshBehaviour). Зрение, дальность захвата, скорости обхода и поиска,
    /// радиус и время поиска - в типе бота (NpcTypeDefinitionSO), здесь - только то, чего у типа нет.
    /// </summary>
    [CreateAssetMenu(menuName = "NPC/Flesh Hunt Settings", fileName = "FleshHuntSettings")]
    public class FleshHuntSettingsSO : ScriptableObject
    {
        [Header("Бродит по морозильнику (места выбирает сам, по своему NavMesh)")]
        [Tooltip("Морозильник делится на клетки такого размера, м: бот помнит, в каких клетках недавно был, и идёт туда, " +
                 "где давно не был.")]
        [SerializeField, Min(1f)] private float m_RoamCellSize = 6f;
        [Tooltip("Через сколько секунд клетка забыта - туда снова тянет.")]
        [SerializeField, Min(1f)] private float m_RoamForgetSeconds = 90f;
        [Tooltip("Только что пройденное место хуже на столько метров пути; через Roam Forget Seconds - уже не хуже.")]
        [SerializeField, Min(0f)] private float m_RoamRecentCost = 40f;
        [Tooltip("Ближе этого (м по прямой) место не берётся - бот не топчется на месте.")]
        [SerializeField, Min(0f)] private float m_RoamMinDistance = 12f;
        [Tooltip("Дальше этого (м по пути) место не берётся.")]
        [SerializeField, Min(1f)] private float m_RoamMaxDistance = 70f;
        [Tooltip("Сколько случайных мест сравнивается при каждом выборе.")]
        [SerializeField, Range(1, 32)] private int m_RoamCandidates = 12;
        [Tooltip("Сколько секунд стоит на месте, дойдя до него (случайно от X до Y). 0 и 0 - сразу идёт дальше.")]
        [SerializeField] private Vector2 m_RoamPause = new(2f, 5f);
        [Tooltip("Ключ анимации/звука, пока стоит (принюхивается). Пусто или нет в профиле - просто стоит.")]
        [SerializeField] private string m_RoamPauseKey = "Sniff";
        [Tooltip("Области морозильника нет (Freezer у FleshBehaviour и область поиска бота пусты): места ищутся в этом " +
                 "радиусе (м) от места, где бот появился.")]
        [SerializeField, Min(5f)] private float m_RoamRadius = 50f;

        [Header("Погоня: тяжёлая туша")]
        [Tooltip("Скорость на прямой = бег игрока x это число. Бег игрока - Run Speed у PlayerMovementStateMachine на игроке " +
                 "(в Player.prefab 5 м/с, бежать можно 8 с подряд); игрока нет - Chase Speed типа бота. Меньше 1 - от бегущего " +
                 "игрока можно просто убежать.")]
        [SerializeField, Range(0.5f, 2f)] private float m_StraightSpeedFactor = 1.2f;
        [Tooltip("Разгон, м/с²: тяжёлый - скорость набирает медленно (и после поворота тоже).")]
        [SerializeField, Min(0.1f)] private float m_Acceleration = 4f;
        [Tooltip("Путь поворачивает круче этого (градусы между ходом бота и направлением к следующему углу пути) - бот " +
                 "начинает терять скорость, и его заносит.")]
        [SerializeField, Range(0f, 180f)] private float m_TurnStartAngle = 25f;
        [Tooltip("Поворот круче этого (градусы) - скорость падает до Turn Speed.")]
        [SerializeField, Range(0f, 180f)] private float m_TurnFullAngle = 80f;
        [Tooltip("Скорость в крутом повороте, м/с (игрок шагом - 2.5, бегом - 5).")]
        [SerializeField, Min(0.1f)] private float m_TurnSpeed = 2.2f;
        [Tooltip("Сцепление в повороте, м/с²: меньше - дольше несёт по прежнему ходу (занос), больше - поворачивает круче.")]
        [SerializeField, Min(0.1f)] private float m_TurnGrip = 6f;
        [Tooltip("Как быстро в погоне разворачивается корпус, градусы в секунду; вместе с ним поворачивается и взгляд.")]
        [SerializeField, Min(1f)] private float m_BodyTurnSpeed = 150f;

        [Header("Звук заноса")]
        [Tooltip("Ключ звука в профиле звуков бота: звучит один раз в начале заноса на повороте (только звук, анимацию заноса " +
                 "аниматор смешивает сам). Пусто или ключа нет в профиле - тишина. Пока игрок схвачен и в убийстве не звучит.")]
        [SerializeField] private string m_SkidSoundKey = "Skid";
        [Tooltip("Занос начался: сброс скорости на повороте (Skid в аниматоре: 0 - прямая, 1 - крутой поворот) дошёл до этого. " +
                 "0,35 - как переход Run -> Skid в Flesh_3.controller.")]
        [SerializeField, Range(0f, 1f)] private float m_SkidSoundStart = 0.35f;
        [Tooltip("Занос кончился: сброс скорости упал ниже этого (меньше Skid Sound Start - на границе звук не повторяется). " +
                 "Следующий звук - только после этого. 0,2 - как переход Skid -> Run в Flesh_3.controller.")]
        [SerializeField, Range(0f, 1f)] private float m_SkidSoundReset = 0.2f;
        [Tooltip("Наименьшая пауза между двумя звуками заноса, с: занос начался раньше - без звука (клипы SkidL/SkidR по 0,8 с).")]
        [SerializeField, Min(0f)] private float m_SkidSoundPause = 1f;

        [Header("Потерял игрока")]
        [Tooltip("Сколько секунд осматривается там, где видел игрока последним; потом ищет вокруг (радиус, время и осмотр " +
                 "на каждом месте - Search в типе бота), потом снова бродит.")]
        [SerializeField, Min(0.5f)] private float m_LookAroundSeconds = 4f;
        [Tooltip("На сколько градусов поворачивается влево и вправо, осматриваясь.")]
        [SerializeField, Range(0f, 180f)] private float m_LookAroundAngle = 70f;
        [Tooltip("За сколько секунд поворачивается влево, вправо и обратно.")]
        [SerializeField, Min(0.5f)] private float m_LookAroundPeriod = 4f;
        [Tooltip("Ключ анимации/звука осмотра.")]
        [SerializeField] private string m_LookAroundKey = "LookAround";

        [Header("Зрение: присевший за укрытием")]
        [Tooltip("Присевшего игрока бот видит только сбоку: луч горизонтально на высоте точки на этой доле его роста от пола " +
                 "(присел - 0,85 м, при 0,25 точка на 0,21 м), от места бота под глазами к игроку. Упёрся в укрытие - не видит, " +
                 "даже вплотную; обошёл укрытие и линия открыта - видит. Кого не видит, того не хватает. Стоящего бот видит " +
                 "штатно (голова или грудь): над столом виден.")]
        [SerializeField, Range(0.05f, 0.5f)] private float m_CrouchedSightPoint = 0.25f;

        [Header("Зрение: занос сбивает взгляд")]
        [Tooltip("Бот потерял игрока, и его занесло на повороте: снова увидеть игрока он не может, пока занос не кончится, корпус " +
                 "не повернётся по ходу и не пройдёт ещё столько секунд. Бежит в это время туда, где видел игрока последним. " +
                 "Расчёт - hunt/sim/chase_sim.py.")]
        [SerializeField, Range(0f, 3f)] private float m_SkidBlindPause = 0.8f;
        [Tooltip("Игрока ближе этого (м) бот видит и после заноса: вплотную мимо него не проскочить.")]
        [SerializeField, Range(0f, 6f)] private float m_SkidBlindNearDistance = 3f;

        [Header("Захват через низкое укрытие")]
        [Tooltip("Игрок стоит там, куда туша не встаёт (щель между высокой и низкой частью островка), бот его видит и ближе " +
                 "подойти не может - хватает через низкую часть с этого расстояния, м. В остальных случаях захват с Catch " +
                 "Distance типа бота (2 м): на открытом месте дальше не хватает. Присевшего за укрытием бот не видит - не хватает.")]
        [SerializeField, Range(2f, 4f)] private float m_ReachOverDistance = 2.85f;
        [Tooltip("На какой высоте от пола бот тянется через укрытие, м: выше низких частей островков (0,9-1,2), ниже высоких " +
                 "(от 2,2). Высокая часть, стена или колонна на этой линии - не хватает. Туши (слой Ignore Raycast) не мешают.")]
        [SerializeField, Range(1.2f, 2.2f)] private float m_ReachHeight = 1.6f;
        [Tooltip("Ключ анимации захвата через укрытие (клип LungeOver). Пусто или нет в профиле - играет обычная атака (Attack).")]
        [SerializeField] private string m_ReachOverKey = "LungeOver";
        [Tooltip("С какой по какую секунду от начала захвата через укрытие бот плавно отходит назад вместе с пойманным игроком, " +
                 "чтобы тело не вошло в стол (клип корень не двигает). У LungeOver хват на 0,6 с, кадр 1,2 с - начало убийства.")]
        [SerializeField] private Vector2 m_RecoilTime = new(0.8f, 1.2f);
        [Tooltip("Отход для низкого укрытия: X - высота укрытия, м (стол 0,9), Y - на сколько отходит, м. Ниже X - тоже Y.")]
        [SerializeField] private Vector2 m_RecoilLowCover = new(0.9f, 0.2f);
        [Tooltip("Отход для высокого укрытия: X - высота, м (штабель 1,2), Y - отход, м. Выше X - тоже Y; между укрытиями - " +
                 "пропорционально. Высота - верх коллайдеров между ботом и игроком; позади меньше места по NavMesh - отходит, " +
                 "насколько может.")]
        [SerializeField] private Vector2 m_RecoilHighCover = new(1.2f, 1.3f);
        [Tooltip("Переносить пойманного через укрытие игрока над укрытием (по дуге, на пол перед ботом). Выключить, когда игрока " +
                 "поведёт клип убийства. Выключено - отход тянет игрока за ботом по прямой.")]
        [SerializeField] private bool m_LiftPlayerOverCover = true;
        [Tooltip("С какой по какую секунду от начала захвата игрока переносит над укрытием (хват у LungeOver на 0,6 с).")]
        [SerializeField] private Vector2 m_LiftTime = new(0.6f, 1.2f);
        [Tooltip("Насколько низ капсулы игрока выше верха укрытия, пока его переносят, м. Высота укрытия - та же, что для отхода.")]
        [SerializeField, Range(0f, 0.3f)] private float m_LiftClearance = 0.075f;
        [Tooltip("Куда ставится игрок: столько метров перед ботом от места, где он встанет после отхода (1,9 - начало клипа " +
                 "убийства). Там тесно - ближе, где капсула игрока встаёт, но не в тушу (радиус бота + радиус игрока).")]
        [SerializeField, Range(1f, 3f)] private float m_LiftLandDistance = 1.9f;

        [Header("Убийство клипом (Kill из Rigged/Flesh_3_Kill.fbx)")]
        [Tooltip("Состояние аниматора и клип убийства в профиле анимаций (Kill Clips). Клипа нет или он выключен - штатная " +
                 "гибель в начале атаки, как раньше.")]
        [SerializeField] private string m_KillState = "Kill";
        [Tooltip("С какой секунды клипа убийства он идёт после рывка: кадр 18 = 0,6 с (30 кадров в секунду). Fade At этого " +
                 "клипа в профиле считается от этого кадра: затемнение на 5,8 с клипа - Fade At 5,2.")]
        [SerializeField, Min(0f)] private float m_KillEntryTime = 0.6f;
        [Tooltip("Обычный захват: сколько секунд от начала рывка (LungeGrab) до убийства - кадр 18 = 0,6 с. Игрок схвачен с " +
                 "начала рывка.")]
        [SerializeField, Min(0f)] private float m_KillFromGrab = 0.6f;
        [Tooltip("Захват через укрытие: сколько секунд от начала LungeOver до убийства - кадр 36 = 1,2 с (к этому времени " +
                 "кончаются отход и перенос игрока; идут дольше - убийство ждёт их до 0,5 с).")]
        [SerializeField, Min(0f)] private float m_KillFromOver = 1.2f;
        [Tooltip("За сколько секунд вид игрока переезжает из его камеры в его глаза в клипе убийства (PlayerEye, кадр Kill Entry " +
                 "Time) - без щелчка: после рывка игрок смотрит на голову туши, в клипе - чуть иначе. 0 - сразу, как у других убийств.")]
        [SerializeField, Range(0f, 1f)] private float m_KillViewBlend = 0.3f;

        [Header("Слух (владелец о нём не говорил - выключен)")]
        [Tooltip("Слышит бег игрока и бежит на звук. На каком расстоянии слышно - у PlayerNoiseController на игроке " +
                 "(в Player.prefab: бег 8 м, шаг и присед 0 - не слышно). Звук из-за двери морозильника не в счёт.")]
        [SerializeField] private bool m_HearingEnabled;
        [Tooltip("Звук выше или ниже бота больше чем на столько метров - с другого этажа, не слышит.")]
        [SerializeField, Min(0f)] private float m_HearingMaxHeight = 3f;

        public float RoamCellSize => m_RoamCellSize;
        public float RoamForgetSeconds => m_RoamForgetSeconds;
        public float RoamRecentCost => m_RoamRecentCost;
        public float RoamMinDistance => m_RoamMinDistance;
        public float RoamMaxDistance => Mathf.Max(m_RoamMaxDistance, m_RoamMinDistance);
        public int RoamCandidates => m_RoamCandidates;
        public float RoamPauseMin => Mathf.Max(0f, Mathf.Min(m_RoamPause.x, m_RoamPause.y));
        public float RoamPauseMax => Mathf.Max(0f, Mathf.Max(m_RoamPause.x, m_RoamPause.y));
        public string RoamPauseKey => m_RoamPauseKey;
        public float RoamRadius => m_RoamRadius;

        public float StraightSpeedFactor => m_StraightSpeedFactor;
        public float Acceleration => m_Acceleration;
        public float TurnStartAngle => Mathf.Min(m_TurnStartAngle, m_TurnFullAngle);
        public float TurnFullAngle => Mathf.Max(m_TurnStartAngle, m_TurnFullAngle);
        public float TurnSpeed => m_TurnSpeed;
        public float TurnGrip => m_TurnGrip;
        public float BodyTurnSpeed => m_BodyTurnSpeed;

        public string SkidSoundKey => m_SkidSoundKey;
        public float SkidSoundStart => m_SkidSoundStart;
        public float SkidSoundReset => Mathf.Min(m_SkidSoundReset, m_SkidSoundStart);
        public float SkidSoundPause => m_SkidSoundPause;

        public float LookAroundSeconds => m_LookAroundSeconds;
        public float LookAroundAngle => m_LookAroundAngle;
        public float LookAroundPeriod => m_LookAroundPeriod;
        public string LookAroundKey => m_LookAroundKey;

        public float CrouchedSightPoint => m_CrouchedSightPoint;
        public float SkidBlindPause => m_SkidBlindPause;
        public float SkidBlindNearDistance => m_SkidBlindNearDistance;
        public float ReachOverDistance => m_ReachOverDistance;
        public float ReachHeight => m_ReachHeight;
        public string ReachOverKey => m_ReachOverKey;
        public float RecoilStart => Mathf.Max(0f, Mathf.Min(m_RecoilTime.x, m_RecoilTime.y));
        public float RecoilEnd => Mathf.Max(0f, Mathf.Max(m_RecoilTime.x, m_RecoilTime.y));
        public Vector2 RecoilLowCover => new(Mathf.Max(0f, m_RecoilLowCover.x), Mathf.Max(0f, m_RecoilLowCover.y));
        public Vector2 RecoilHighCover => new(Mathf.Max(0f, m_RecoilHighCover.x), Mathf.Max(0f, m_RecoilHighCover.y));
        public bool LiftPlayerOverCover => m_LiftPlayerOverCover;
        public float LiftStart => Mathf.Max(0f, Mathf.Min(m_LiftTime.x, m_LiftTime.y));
        public float LiftEnd => Mathf.Max(0f, Mathf.Max(m_LiftTime.x, m_LiftTime.y));
        public float LiftClearance => m_LiftClearance;
        public float LiftLandDistance => m_LiftLandDistance;
        public string KillState => m_KillState;
        public float KillEntryTime => m_KillEntryTime;
        public float KillFromGrab => m_KillFromGrab;
        public float KillFromOver => m_KillFromOver;
        public float KillViewBlend => m_KillViewBlend;

        public bool HearingEnabled => m_HearingEnabled;
        public float HearingMaxHeight => m_HearingMaxHeight;
    }
}
