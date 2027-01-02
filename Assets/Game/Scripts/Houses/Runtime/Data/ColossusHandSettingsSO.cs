using UnityEngine;

namespace Game.Scripts.Houses.Runtime.Data
{
    /// <summary>
    /// Рука колосса: когда бьёт, сколько длится каждый шаг, кого убивает, как ловит. Длины шагов - как у клипов
    /// Colossus_Hand: поменялся клип - поменять здесь.
    /// </summary>
    [CreateAssetMenu(menuName = "Game/Houses/Colossus Hand Settings", fileName = "ColossusHandSettings")]
    public class ColossusHandSettingsSO : ScriptableObject
    {
        [Header("Когда бьёт")]
        [Tooltip("Игрок стоит на уступе дольше этого - рука поднимается, секунды. До самого удара ещё Rise + Contact.")]
        [Min(0f)] public float LedgeSeconds = 7f;
        [Tooltip("То же на первом уступе (галочка у LedgeZone).")]
        [Min(0f)] public float FirstLedgeSeconds = 12f;
        [Tooltip("После ухода руки уступы не считаются ещё столько секунд. Триггеры и удары по сюжету не ждут.")]
        [Min(0f)] public float RestBetweenSeconds = 3f;

        [Header("Удар: длины клипов, секунды")]
        [Tooltip("Rise: гул, рука встаёт из тумана. Время спрятаться.")]
        [Min(0.1f)] public float RiseSeconds = 3f;
        [Tooltip("Slam: замах, удар, отдача.")]
        [Min(0.1f)] public float SlamSeconds = 1f;
        [Tooltip("На какой секунде Slam ладонь касается стены.")]
        [Min(0f)] public float ContactSeconds = 0.5f;
        [Tooltip("Rest: сколько ещё ладонь лежит на стене.")]
        [Min(0f)] public float RestSeconds = 0.5f;
        [Tooltip("Retreat: отлипает и уходит вниз.")]
        [Min(0.1f)] public float RetreatSeconds = 2.5f;

        [Header("Удар: куда и кого")]
        [Tooltip("Пока рука поднимается, она идёт за игроком вдоль стены не быстрее этого, м/с.")]
        [Min(0f)] public float FollowSpeed = 3f;
        [Tooltip("Середина ладони - на этой высоте над ногами игрока, м.")]
        public float AimHeight = 1f;
        [Tooltip("Игрок смотрит вдоль уступа - рука приходит с той стороны, куда он смотрит, под этим углом к вертикали: прямо " +
                 "снизу её видно поздно, у края кадра. 0 - всегда как у LedgeZone. Удары по сюжету это не меняет.")]
        [Range(0f, 75f)] public float LookArmAngle = 60f;
        [Tooltip("Взгляд отвёрнут вдоль стены меньше чем на столько градусов (смотрит от стены или на неё) - угол руки берётся " +
                 "у LedgeZone.")]
        [Range(0f, 90f)] public float LookSideDegrees = 20f;
        [Tooltip("Удар убивает игрока вне укрытия не дальше этого от середины ладони, м.")]
        [Min(0f)] public float KillRadius = 9f;
        [Tooltip("Убит ударом: за сколько секунд темнеет экран.")]
        [Min(0f)] public float SlamFadeSeconds = 0.07f;
        [Tooltip("...и сколько секунд темно, пока слышен удар, до возврата к сохранению.")]
        [Min(0f)] public float SlamDarkSeconds = 1.6f;

        [Header("Подход вдоль стены (уступы с галочкой Is Along Wall)")]
        [Tooltip("Сдвиг всей руки вдоль неё самой, м: меньше нуля - к плечу. По горизонтали - секунды от начала подъёма. К касанию " +
                 "(Rise + Contact) все три кривые приходят в 0. Подобраны по модели руки, дома и стены с дверью вместе с клипами " +
                 "Rise и Slam: поменялся клип - подобрать заново.")]
        public AnimationCurve AlongWallShift = new();
        [Tooltip("Сдвиг к дому, м: больше нуля - ближе к стене дома.")]
        public AnimationCurve AlongWallPress = new();
        [Tooltip("Наклон руки, градусы: больше нуля - пальцы к стене.")]
        public AnimationCurve AlongWallTilt = new();

        [Header("Падение")]
        [Tooltip("Игрок пролетел вниз от последней опоры больше этого - рука его ловит, м.")]
        [Min(1f)] public float FallMeters = 4.5f;
        [Tooltip("Catch: длина клипа, секунды.")]
        [Min(0.1f)] public float CatchSeconds = 3.6f;
        [Tooltip("За сколько секунд вид игрока переезжает в глаза из анимации.")]
        [Min(0f)] public float CatchBlendSeconds = 0.2f;
        [Tooltip("На какой секунде Catch уже совсем темно.")]
        [Min(0f)] public float CatchDarkAt = 3.1f;
        [Tooltip("За сколько секунд до этого экран начинает темнеть.")]
        [Min(0f)] public float CatchFadeSeconds = 0.45f;
        [Tooltip("Сколько секунд темно до возврата к сохранению.")]
        [Min(0f)] public float CatchDarkSeconds = 0.9f;

        [Header("Что трясётся вокруг")]
        [Tooltip("Цепи дрожат, пока рука поднимается: сдвиг, м.")]
        [Min(0f)] public float ChainTremble = 0.05f;
        [Tooltip("Дрожаний в секунду.")]
        [Min(0f)] public float ChainTrembleRate = 14f;
        [Tooltip("Удар: лампы мигают не дальше этого от игрока, м.")]
        [Min(0f)] public float LampRadius = 12f;
        [Tooltip("Удар: пыль с потолка сыплется не дальше этого от игрока, м.")]
        [Min(0f)] public float DustRadius = 12f;

        /// <summary>Подход вдоль стены: насколько рука сдвинута и повёрнута в своих осях через столько секунд от начала подъёма.</summary>
        public Pose GetAlongWallShift(float seconds)
        {
            var shift = new Vector3(0f, AlongWallShift.Evaluate(seconds), AlongWallPress.Evaluate(seconds));
            return new Pose(shift, Quaternion.AngleAxis(AlongWallTilt.Evaluate(seconds), Vector3.right));
        }
    }
}
