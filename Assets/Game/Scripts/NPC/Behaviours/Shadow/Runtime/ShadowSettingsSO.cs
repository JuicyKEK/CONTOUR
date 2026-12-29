using Game.Scripts.Audio.Footsteps;
using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.Shadow
{
    /// <summary>
    /// Числа ElevatorShadow в подвале: брожение рядом с игроком, слух, осмотр шкафов. Скорости, зрение, дальность погони и
    /// убийство - в типе бота (NpcTypeDefinitionSO).
    /// </summary>
    [CreateAssetMenu(menuName = "Game/NPC/Shadow Settings", fileName = "ShadowSettings")]
    public class ShadowSettingsSO : ScriptableObject
    {
        [Header("Брожение")]
        [Tooltip("\"Рядом с игроком\" - не дальше этого, м по полу (длина пути по NavMesh).")]
        [SerializeField, Min(2f)] private float m_NearDistance = 10f;

        [Tooltip("Какую долю времени бот держится рядом с игроком (0,6 - 60%), остальное - дальше.")]
        [SerializeField, Range(0f, 1f)] private float m_NearShare = 0.6f;

        [Tooltip("Рядом бот выбирает места не ближе этого к игроку, м по полу: он не знает, где игрок, и к нему вплотную не идёт.")]
        [SerializeField, Min(0f)] private float m_NearMinDistance = 3f;

        [Tooltip("Уходя, бот выбирает места в стольких метрах от себя (по прямой).")]
        [SerializeField] private Vector2 m_AwayRadius = new(10f, 30f);

        [Tooltip("Уходя, бот выбирает места не ближе этого к игроку, м по полу (длина пути по NavMesh, не прямая): шаги по воде затихают.")]
        [SerializeField, Min(0f)] private float m_AwayMinDistance = 15f;

        [Tooltip("Сколько мест бот пробует, выбирая, куда идти.")]
        [SerializeField, Min(1)] private int m_PickAttempts = 20;

        [Tooltip("Пауза на месте, куда пришёл, с (от и до).")]
        [SerializeField] private Vector2 m_RoamPause = new(1f, 4f);

        [Tooltip("Действие на паузе (ключ анимации и звука). Пусто - просто стоит.")]
        [SerializeField] private string m_RoamPauseKey = "";

        [Tooltip("Как часто (с) бот меряет путь до игрока и проверяет, годится ли место, куда идёт.")]
        [SerializeField, Min(0.2f)] private float m_CheckInterval = 1f;

        [Header("Брожение: соседние коридоры")]
        [Tooltip("Бот предпочитает места, путь к которым не подходит к игроку ближе этого (м по полу), откуда игрока не видно и по " +
                 "дороге куда его не видно (дальность и угол зрения - из типа бота). Таких нет - берёт лучшее из найденных. 0 - не выбирает.")]
        [SerializeField, Min(0f)] private float m_RouteClearance = 6f;

        [Tooltip("Доля заходов к игроку, когда бот берёт место рядом, не выбирая укрытое: так он иногда проходит мимо игрока " +
                 "(0,25 - примерно раз в четыре захода). Заход - каждое возвращение к игроку после отлучки.")]
        [SerializeField, Range(0f, 1f)] private float m_OpenApproachChance = 0.25f;

        [Tooltip("Через сколько метров по дороге к месту проверять, не видно ли оттуда игрока.")]
        [SerializeField, Min(0.5f)] private float m_RouteCheckStep = 1.5f;

        [Header("Запас времени на отлучку")]
        [Tooltip("Рядом с игроком копится запас (с) на отлучку, вдали тратится. Запаса больше этого не копится, долга больше этого нет.")]
        [SerializeField, Min(0.5f)] private float m_ReserveMax = 8f;

        [Tooltip("С таким запасом (с) бот уходит от игрока.")]
        [SerializeField, Min(0f)] private float m_ReserveLeave = 6f;

        [Tooltip("С таким запасом (с) бот возвращается к игроку (дорога назад тоже идёт в отлучку).")]
        [SerializeField] private float m_ReserveReturn = 1f;

        [Tooltip("Сколько секунд после загрузки подвала (в том числе после смерти и возврата к лифту) бот начинает с отлучки: " +
                 "бродит не ближе Away Min Distance от игрока. Увидел или услышал игрока раньше - дальше как обычно. Доля Near " +
                 "Share считается после этого времени. 0 - сразу как обычно.")]
        [SerializeField, Min(0f)] private float m_StartAwaySeconds = 60f;

        [Tooltip("Поверхность, шаги по которой слышно дальше всего (вода подвала, FootstepSurface_Water). В отлучку после загрузки " +
                 "место и вся дорога к нему ещё и по прямой (слух идёт сквозь стены) дальше, чем по ней слышно обычный шаг игрока, - " +
                 "это то же число, по которому бот слышит. Пусто - только по пути (Away Min Distance).")]
        [SerializeField] private FootstepSurfaceSO m_StartAwayLoudSurface;

        [Tooltip("Запас к расстоянию, на котором слышно шаг, м: игрок успевает подойти, пока бот не перепроверил место (раз в " +
                 "Check Interval).")]
        [SerializeField, Min(0f)] private float m_StartAwayHearingMargin = 3.5f;

        [Header("Слух")]
        [Tooltip("Слышит шум игрока (шаги по воде, бег): идёт туда со скоростью поиска.")]
        [SerializeField] private bool m_HearingEnabled = true;

        [Tooltip("Звук выше или ниже бота больше чем на столько метров - с другого этажа.")]
        [SerializeField, Min(0.5f)] private float m_HearingMaxHeight = 3f;

        [Header("Осмотр места, где потерял игрока")]
        [SerializeField, Min(0f)] private float m_LookAroundSeconds = 4f;
        [SerializeField, Range(0f, 180f)] private float m_LookAroundAngle = 70f;
        [SerializeField, Min(0.5f)] private float m_LookAroundPeriod = 4f;

        [Tooltip("Действие осмотра (ключ анимации и звука).")]
        [SerializeField] private string m_LookAroundKey = "LookAround";

        [Header("Шкафы")]
        [Tooltip("Осматривает ряды шкафов, у которых место осмотра не дальше этого от места, где потерял игрока, м по прямой.")]
        [SerializeField, Min(1f)] private float m_LockerSearchRadius = 10f;

        [Tooltip("Сколько ближайших рядов осматривает за один поиск.")]
        [SerializeField, Min(1)] private int m_MaxRows = 2;

        [Tooltip("Сколько шкафов открывает в ряду (от и до).")]
        [SerializeField] private Vector2Int m_LockersPerRow = new(1, 2);

        [Tooltip("Игрок в этом ряду: с таким шансом за одно осматривание ряда открывает и его шкаф (0,2 - 20%). Иначе - соседние.")]
        [SerializeField, Range(0f, 1f)] private float m_PlayerLockerChance = 0.2f;

        [Tooltip("Не дошёл до места осмотра шкафа за столько секунд - пропускает этот шкаф.")]
        [SerializeField, Min(1f)] private float m_ApproachTimeout = 15f;

        [Tooltip("Поворот к шкафу, градусов в секунду.")]
        [SerializeField, Min(30f)] private float m_FaceSpeed = 360f;

        [Header("Клипы у шкафа (состояния аниматора)")]
        [SerializeField] private string m_OpenState = "Locker_Open";
        [SerializeField, Min(0.1f)] private float m_OpenSeconds = 4.2f;
        [SerializeField] private string m_LookState = "Locker_Look";
        [SerializeField, Min(0.1f)] private float m_LookSeconds = 4.6f;
        [SerializeField] private string m_CloseState = "Locker_Close";
        [SerializeField, Min(0.1f)] private float m_CloseSeconds = 2.8f;

        [Tooltip("Угол дверцы (градусов) по секундам клипа Locker_Open; между точками линейно.")]
        [SerializeField] private AnimationCurve m_OpenCurve = Linear(0f, 0f, 1f, 0f, 1.1f, 4f, 1.42f, 5f, 1.75f, 16f, 2.15f, 38f,
            2.4f, 52f, 2.68f, 72f, 3f, 96f, 3.3f, 109f, 3.45f, 110f);

        [Tooltip("Угол дверцы (градусов) по секундам клипа Locker_Close; между точками линейно.")]
        [SerializeField] private AnimationCurve m_CloseCurve = Linear(0f, 110f, 1.02f, 110f, 1.14f, 107f, 1.32f, 92f, 1.46f, 66f,
            1.68f, 0f, 1.76f, 5f, 1.88f, 0f);

        [Tooltip("Секунда клипа Locker_Open, когда звучит медленное открывание дверцы (она трогается).")]
        [SerializeField, Min(0f)] private float m_OpenSoundTime = 1f;

        [Tooltip("Секунда клипа Locker_Close, когда звучит удар дверцы.")]
        [SerializeField, Min(0f)] private float m_SlamTime = 1.68f;

        [Tooltip("Игрок внутри: на этой секунде Locker_Look (лицо ближе всего) бот вытаскивает его и убивает.")]
        [SerializeField, Min(0f)] private float m_KillLookTime = 3f;

        [Tooltip("За сколько секунд игрока вытаскивает из шкафа к месту убийства.")]
        [SerializeField, Min(0.05f)] private float m_PullSeconds = 0.35f;

        [Header("Если клипов у шкафа нет")]
        [Tooltip("Заглядывает этим состоянием аниматора.")]
        [SerializeField] private string m_FallbackLookState = "ClawFan";
        [SerializeField, Min(0.1f)] private float m_FallbackLookSeconds = 5.4f;
        [SerializeField, Min(0.1f)] private float m_FallbackDoorSeconds = 1f;

        [Tooltip("Без клипа - на этой секунде заглядывания вытаскивает игрока.")]
        [SerializeField, Min(0f)] private float m_FallbackKillTime = 1f;

        [Header("Убийство из шкафа")]
        [Tooltip("Расстояние от бота до игрока в клипе убийства, если в профиле анимаций его нет, м.")]
        [SerializeField, Min(0.3f)] private float m_KillDistance = 1f;

        public float NearDistance => m_NearDistance;
        public float NearShare => m_NearShare;
        public float NearMinDistance => m_NearMinDistance;
        public Vector2 AwayRadius => m_AwayRadius;
        public float AwayMinDistance => m_AwayMinDistance;
        public int PickAttempts => Mathf.Max(1, m_PickAttempts);
        public float RouteClearance => m_RouteClearance;
        public float OpenApproachChance => m_OpenApproachChance;
        public float RouteCheckStep => Mathf.Max(0.5f, m_RouteCheckStep);
        public float ReserveMax => m_ReserveMax;
        public float ReserveLeave => Mathf.Min(m_ReserveLeave, m_ReserveMax);
        public float ReserveReturn => Mathf.Min(m_ReserveReturn, ReserveLeave);
        public float StartAwaySeconds => m_StartAwaySeconds;

        /// <summary>
        /// Отлучка после загрузки: место и дорога не ближе этого к игроку по прямой, м (сколько слышно обычный шаг по Start Away
        /// Loud Surface, плюс запас). 0 - не проверяется.
        /// </summary>
        public float StartAwayClearance
        {
            get
            {
                float radius = m_StartAwayLoudSurface != null && m_StartAwayLoudSurface.TryGetNoise(PlayerGait.Walk, out float noise)
                    ? noise : 0f;
                return radius > 0f ? radius + m_StartAwayHearingMargin : 0f;
            }
        }
        public float RoamPauseMin => Mathf.Min(m_RoamPause.x, m_RoamPause.y);
        public float RoamPauseMax => Mathf.Max(m_RoamPause.x, m_RoamPause.y);
        public string RoamPauseKey => m_RoamPauseKey;
        public float CheckInterval => m_CheckInterval;
        public bool HearingEnabled => m_HearingEnabled;
        public float HearingMaxHeight => m_HearingMaxHeight;
        public float LookAroundSeconds => m_LookAroundSeconds;
        public float LookAroundAngle => m_LookAroundAngle;
        public float LookAroundPeriod => m_LookAroundPeriod;
        public string LookAroundKey => m_LookAroundKey;
        public float LockerSearchRadius => m_LockerSearchRadius;
        public int MaxRows => m_MaxRows;
        public int LockersPerRowMin => Mathf.Max(1, Mathf.Min(m_LockersPerRow.x, m_LockersPerRow.y));
        public int LockersPerRowMax => Mathf.Max(1, Mathf.Max(m_LockersPerRow.x, m_LockersPerRow.y));
        public float PlayerLockerChance => m_PlayerLockerChance;
        public float ApproachTimeout => m_ApproachTimeout;
        public float FaceSpeed => m_FaceSpeed;
        public string OpenState => m_OpenState;
        public float OpenSeconds => m_OpenSeconds;
        public string LookState => m_LookState;
        public float LookSeconds => m_LookSeconds;
        public string CloseState => m_CloseState;
        public float CloseSeconds => m_CloseSeconds;
        public float OpenSoundTime => m_OpenSoundTime;
        public float SlamTime => m_SlamTime;
        public float KillLookTime => m_KillLookTime;
        public float PullSeconds => m_PullSeconds;
        public string FallbackLookState => m_FallbackLookState;
        public float FallbackLookSeconds => m_FallbackLookSeconds;
        public float FallbackDoorSeconds => m_FallbackDoorSeconds;
        public float FallbackKillTime => m_FallbackKillTime;
        public float KillDistance => m_KillDistance;

        public float OpenAngle(float seconds)
        {
            return Evaluate(m_OpenCurve, seconds, 110f);
        }

        public float CloseAngle(float seconds)
        {
            return Evaluate(m_CloseCurve, seconds, 0f);
        }

        private static float Evaluate(AnimationCurve curve, float seconds, float fallback)
        {
            return curve != null && curve.length > 0 ? curve.Evaluate(seconds) : fallback;
        }

        // Пары «секунда, угол»; между точками - прямые.
        private static AnimationCurve Linear(params float[] pairs)
        {
            var keys = new Keyframe[pairs.Length / 2];

            for (int i = 0; i < keys.Length; i++)
            {
                keys[i] = new Keyframe(pairs[2 * i], pairs[2 * i + 1]);
            }

            for (int i = 0; i < keys.Length; i++)
            {
                float inSlope = i > 0 ? Slope(keys[i - 1], keys[i]) : 0f;
                float outSlope = i < keys.Length - 1 ? Slope(keys[i], keys[i + 1]) : 0f;
                keys[i].inTangent = inSlope;
                keys[i].outTangent = outSlope;
            }

            return new AnimationCurve(keys);
        }

        private static float Slope(Keyframe a, Keyframe b)
        {
            float dt = b.time - a.time;
            return dt > 1e-5f ? (b.value - a.value) / dt : 0f;
        }
    }
}
