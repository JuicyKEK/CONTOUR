using UnityEngine;

namespace Game.Scripts.Houses.Runtime.Data
{
    /// <summary>
    /// Качка подвешенных домов: как качается дом, в котором игрок, что это делает с камерой, игроком и вещами, и как
    /// качаются соседи. Всё можно менять прямо в игре.
    /// </summary>
    [CreateAssetMenu(menuName = "Game/Houses/House Sway Settings", fileName = "HouseSwaySettings")]
    public class HouseSwaySettingsSO : ScriptableObject
    {
        [Header("Дом, в котором игрок")]
        public SwayMotionSettings House = new();
        [Tooltip("Первый мах после удара в полную силу, градусы.")]
        [Min(0f)] public float HitDegrees = 7f;
        [Tooltip("Сильнее этого дом не раскачивается, сколько ни бей, градусы.")]
        [Min(0.1f)] public float MaxDegrees = 7f;
        [Tooltip("Удар мимо середины стены ещё и поворачивает дом: градусов на метр от середины.")]
        [Min(0f)] public float TwistDegreesPerMeter = 0.2f;
        [Tooltip("Сильнее этого дом не поворачивается, градусы.")]
        [Min(0f)] public float MaxTwistDegrees = 2f;
        [Tooltip("Игрок ушёл с балкона у двери и первого уступа (SwayRestZone) - за сколько секунд качка плавно включается.")]
        [Min(0.1f)] public float RampSeconds = 6f;

        [Header("Соседние дома")]
        [Tooltip("Соседи качаются сами по себе, каждый в своё время: действуют только поля лёгкой качки.")]
        public SwayMotionSettings Neighbour = new() { BreezeDegrees = 1.6f, BreezeTwistDegrees = 1.2f, BreezePeriod = 8f };

        [Header("Камера")]
        [Tooltip("Насколько голова игрока держится прямо, пока дом кренится: 1 - ровно по вертикали (комната видна наклонённой), " +
                 "0 - кренится вместе с домом (наклона не видно).")]
        [Range(0f, 1f)] public float CameraTilt = 1f;

        [Header("Игрока тянет вниз по наклону")]
        [Tooltip("Наклон меньше этого игрок не чувствует, градусы.")]
        [Min(0f)] public float DriftFromDegrees = 0.8f;
        [Tooltip("Скорость, с которой его сносит, на каждый градус сверх этого, м/с.")]
        [Min(0f)] public float DriftSpeedPerDegree = 0.07f;
        [Tooltip("На уступе и во впадине сносит слабее: доля от сноса на этаже.")]
        [Range(0f, 1f)] public float OutdoorDriftShare = 0.35f;
        [Tooltip("С края не сталкивает: если дальше этого по ходу сноса пола уже нет, игрок стоит на месте, м.")]
        [Min(0.31f)] public float DriftEdgeMeters = 0.45f;

        [Header("Незакреплённые вещи")]
        [Tooltip("Во сколько раз тяжесть наклоняется сильнее, чем дом: вещи с обычным трением на 7 градусах не едут.")]
        [Range(1f, 6f)] public float GravityTilt = 3f;
        [Tooltip("Пока размах качки больше этого, вещи не засыпают, градусы.")]
        [Min(0f)] public float LooseWakeDegrees = 1f;
        [Tooltip("Двигаются вещи только на этаже игрока: не дальше этого по высоте, м.")]
        [Min(0.5f)] public float LooseHeight = 2.8f;
        [Tooltip("Удар: с какой скоростью вещи срывает с места, м/с.")]
        [Min(0f)] public float LooseHitSpeed = 1.4f;
        [Tooltip("Удар: с какой скоростью их подбрасывает, м/с.")]
        [Min(0f)] public float LooseHitLift = 0.9f;
        [Tooltip("Вещь стукнулась быстрее этого - звучит, м/с.")]
        [Min(0f)] public float LooseSoundSpeed = 1.1f;
        [Tooltip("Одна вещь звучит не чаще, секунды.")]
        [Min(0f)] public float LooseSoundPause = 0.5f;
        [Tooltip("Две разные вещи на этаже звучат не чаще, секунды.")]
        [Min(0f)] public float LooseSoundGap = 0.12f;
        [Tooltip("Столько секунд после удара звучит только одна вещь: сам удар и так громкий.")]
        [Min(0f)] public float LooseQuietAfterHit = 0.8f;

        [Header("Люстры и всё, что висит")]
        [Tooltip("Секунд на одно качание люстры.")]
        [Min(0.2f)] public float HangingPeriod = 1.7f;
        [Tooltip("За сколько секунд её размах падает до десятой части.")]
        [Min(0.2f)] public float HangingDecaySeconds = 6f;
        [Tooltip("Удар в полную силу: на сколько градусов она отлетает.")]
        [Min(0f)] public float HangingHitDegrees = 22f;
        [Tooltip("Дальше этого не отклоняется, градусы.")]
        [Min(0f)] public float HangingMaxDegrees = 40f;

        [Header("Свободные створки (шкафы, форточки, сорванные двери)")]
        [Tooltip("Насколько сильно наклон тянет створку: ускорение на градус наклона, градусы/с за секунду.")]
        [Min(0f)] public float LeafPull = 45f;
        [Tooltip("Как быстро створка теряет ход, доля скорости в секунду.")]
        [Min(0f)] public float LeafDrag = 0.7f;
        [Tooltip("Удар в полную силу: скорость, с которой створку срывает, градусы/с.")]
        [Min(0f)] public float LeafHitSpeed = 220f;
        [Tooltip("Сколько скорости остаётся, когда створка стукнула об упор.")]
        [Range(0f, 0.95f)] public float LeafBounce = 0.3f;
        [Tooltip("Стукнула быстрее этого - звучит, градусы/с.")]
        [Min(0f)] public float LeafSoundSpeed = 60f;

        [Header("Скрип от качки: громкость")]
        [Tooltip("Тихий скрип набирает полную громкость к этой доле наибольшего размаха.")]
        [Range(0.01f, 1f)] public float LowFullAt = 0.25f;
        [Tooltip("Громкий стон начинается с этой доли наибольшего размаха...")]
        [Range(0f, 1f)] public float HighFrom = 0.2f;
        [Tooltip("...и к этой доле - в полную громкость.")]
        [Range(0f, 1f)] public float HighTo = 0.8f;
        [Tooltip("Громкость в крайних точках, где дом на миг замирает, - доля от громкости в середине хода.")]
        [Range(0f, 1f)] public float TurnLoudness = 0.65f;
        [Tooltip("За сколько секунд скрип набирает полную громкость: сразу после удара вместе с ним был бы перегруз.")]
        [Min(0.01f)] public float LoopRiseSeconds = 0.8f;
    }
}
