using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.Faceless
{
    /// <summary>
    /// Числа Faceless: когда считается, что игрок смотрит ему в лицо, как быстро копится взгляд, когда монстр предупреждает и
    /// когда бросает погоню. Скорости, дальность захвата и двери - в типе бота (NpcTypeDefinitionSO).
    /// </summary>
    [CreateAssetMenu(menuName = "NPC/Faceless Gaze Settings", fileName = "FacelessGazeSettings")]
    public class FacelessGazeSettingsSO : ScriptableObject
    {
        [Header("Когда игрок смотрит в лицо")]
        [Tooltip("Лицо не дальше этого от середины экрана, градусы. По вертикали от середины до края экрана 30.")]
        [SerializeField, Range(1f, 45f)] private float m_CenterAngle = 11f;
        [Tooltip("Радиус лица, м: вблизи лицо занимает больше экрана, и к углу добавляется его размер.")]
        [SerializeField, Min(0f)] private float m_FaceRadius = 0.13f;
        [Tooltip("Лицо повёрнуто к игроку не больше чем на столько градусов в сторону. Больше - игрок видит профиль или затылок, это не в счёт.")]
        [SerializeField, Range(10f, 180f)] private float m_FaceTurnAngle = 75f;
        [Tooltip("Дальше этого взгляд не копится, м.")]
        [SerializeField, Min(0.1f)] private float m_MaxDistance = 15f;

        [Header("Как быстро копится взгляд")]
        [Tooltip("Вблизи (ближе Near Distance) взгляд накапливается полностью за столько секунд.")]
        [SerializeField, Min(0.05f)] private float m_NearSeconds = 0.9f;
        [Tooltip("Вблизи - это ближе стольких метров.")]
        [SerializeField, Min(0f)] private float m_NearDistance = 2f;
        [Tooltip("Издали (дальше Far Distance) - за столько секунд. Между ними - плавно.")]
        [SerializeField, Min(0.05f)] private float m_FarSeconds = 1.8f;
        [Tooltip("Издали - это дальше стольких метров.")]
        [SerializeField, Min(0.1f)] private float m_FarDistance = 12f;
        [Tooltip("Игрок отвёл глаза: полный взгляд спадает до нуля за столько секунд.")]
        [SerializeField, Min(0.05f)] private float m_ForgetSeconds = 1.5f;

        [Header("Предупреждение")]
        [Tooltip("С какой доли взгляда монстр предупреждает: трещит шеей и поворачивает голову к игроку.")]
        [SerializeField, Range(0.05f, 1f)] private float m_WarningLevel = 0.5f;
        [Tooltip("Игрок отвёл глаза, и взгляд упал до этой доли - монстр возвращается к своему делу.")]
        [SerializeField, Range(0f, 1f)] private float m_CalmLevel = 0.15f;
        [Tooltip("Анимация предупреждения: состояние аниматора или ключ профиля анимаций.")]
        [SerializeField] private string m_WarningAnimationKey = "Warning";
        [Tooltip("Звук предупреждения: ключ профиля звуков.")]
        [SerializeField] private string m_WarningSoundKey = "NeckCrack";
        [Tooltip("С какой секунды играет звук предупреждения: в начале записи треска ещё нет.")]
        [SerializeField, Min(0f)] private float m_WarningSoundStart = 0.35f;

        [Header("Погоня")]
        [Tooltip("Не видит игрока столько секунд подряд (или тот спрятался) - бросает погоню и возвращается на место.")]
        [SerializeField, Min(0f)] private float m_LoseSightSeconds = 4f;

        public float MaxDistance => m_MaxDistance;
        public float ForgetSeconds => m_ForgetSeconds;
        public float WarningLevel => m_WarningLevel;
        public float CalmLevel => Mathf.Min(m_CalmLevel, m_WarningLevel);
        public string WarningAnimationKey => m_WarningAnimationKey;
        public string WarningSoundKey => m_WarningSoundKey;
        public float WarningSoundStart => m_WarningSoundStart;
        public float LoseSightSeconds => m_LoseSightSeconds;

        /// <summary>За сколько секунд взгляд накапливается полностью с этого расстояния.</summary>
        public float FillSeconds(float distance)
        {
            return Mathf.Lerp(m_NearSeconds, m_FarSeconds, Mathf.InverseLerp(m_NearDistance, m_FarDistance, distance));
        }

        /// <summary>
        /// Лицо у середины экрана игрока, повёрнуто к нему и не слишком далеко. Стены здесь не проверяются.
        /// </summary>
        /// <param name="distance">От глаз игрока до лица, м.</param>
        /// <param name="screenAngle">Между взглядом игрока и направлением на лицо, градусы.</param>
        /// <param name="faceTurn">Насколько лицо отвёрнуто от игрока, градусы (0 - прямо на него).</param>
        public bool IsFaceInGaze(float distance, float screenAngle, float faceTurn)
        {
            if (distance > m_MaxDistance || faceTurn > m_FaceTurnAngle)
            {
                return false;
            }

            float faceSize = Mathf.Atan2(m_FaceRadius, Mathf.Max(distance, 0.01f)) * Mathf.Rad2Deg;
            return screenAngle <= m_CenterAngle + faceSize;
        }
    }
}
