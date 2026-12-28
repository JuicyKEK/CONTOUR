using Game.Scripts.Contracts;
using Game.Scripts.NPC.Behaviours.Common;
using JuicyDI;
using JuicyDI.Attributes;
using UnityEngine;

namespace Game.Scripts.Scares
{
    /// <summary>
    /// Огромный глаз в наросте на стене магазина (слова владельца: «добавить хтонь и огромный глаз что будет следить за
    /// игроком»). Видит игрока - веки распахнуты, взгляд рывками идёт за камерой игрока; не видит (загорожен или дальше
    /// Sight Distance) - веки прикрыты, взгляд блуждает (WallEyeGaze). Изредка моргает: чем ближе игрок, тем реже.
    /// Только вид: на игру не влияет. Пока глаза нет на экране, ничего не считается, а веки прикрыты - попав в кадр, он
    /// каждый раз замечает игрока заново.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(400)]
    [DisallowMultipleComponent]
    public class WallEyeView : MonoBehaviour, ISequence, IUpdateSequence
    {
        private const float SightInterval = 0.2f;
        private const float NoBlink = -1f;

        [Inject] private IPlayerLocator m_PlayerLocator;

        [Header("Модель")]
        [Tooltip("Глазное яблоко: центр вращения - в центре глаза, +Z смотрит из стены, +Y - вверх.")]
        [SerializeField] private Transform m_Eyeball;
        [Tooltip("Рендерер глазного яблока: по нему видно, есть ли глаз на экране.")]
        [SerializeField] private Renderer m_EyeRenderer;
        [Tooltip("Верхнее веко. Как стоит в префабе - распахнуто; закрывается поворотом вокруг своей X.")]
        [SerializeField] private Transform m_UpperLid;
        [Tooltip("Нижнее веко. Как стоит в префабе - распахнуто; закрывается поворотом вокруг своей X.")]
        [SerializeField] private Transform m_LowerLid;

        [Header("Взгляд")]
        [Tooltip("Дальше этих углов от оси стены глаз не поворачивается, градусы: X - вбок, Y - вверх и вниз.")]
        [SerializeField] private Vector2 m_MaxAngles = new(38f, 28f);
        [Tooltip("Игрок ушёл от взгляда дальше этого угла - глаз рывком догоняет, градусы.")]
        [SerializeField, Min(0.1f)] private float m_JumpAngle = 2f;
        [Tooltip("Размах мелкого дрожания, градусы. 0 - не дрожит.")]
        [SerializeField, Min(0f)] private float m_TremorAngle = 0.3f;
        [Tooltip("Дальше этого расстояния глаз игрока не видит, м.")]
        [SerializeField, Min(0f)] private float m_SightDistance = 18f;

        [Header("Пока игрока не видно")]
        [Tooltip("Скорость блуждающего взгляда, градусов в секунду.")]
        [SerializeField, Min(1f)] private float m_WanderSpeed = 15f;
        [Tooltip("Сколько секунд взгляд стоит на одной точке: случайно от X до Y.")]
        [SerializeField] private Vector2 m_WanderPause = new(0.8f, 2.5f);
        [Tooltip("Насколько открыты веки: 1 - распахнуты, 0 - закрыты.")]
        [SerializeField, Range(0f, 1f)] private float m_CalmOpenness = 0.7f;

        [Header("Веки")]
        [Tooltip("На сколько градусов вокруг своей X поворачивается верхнее веко от распахнутого до закрытого.")]
        [SerializeField, Range(-180f, 180f)] private float m_UpperClosedAngle = 45f;
        [Tooltip("На сколько градусов вокруг своей X поворачивается нижнее веко от распахнутого до закрытого.")]
        [SerializeField, Range(-180f, 180f)] private float m_LowerClosedAngle = -45f;
        [Tooltip("За сколько секунд веки распахиваются, когда глаз увидел игрока.")]
        [SerializeField, Min(0.01f)] private float m_OpenSeconds = 0.12f;
        [Tooltip("За сколько секунд веки прикрываются, когда глаз потерял игрока.")]
        [SerializeField, Min(0.01f)] private float m_CalmSeconds = 0.8f;

        [Header("Моргание")]
        [Tooltip("Сколько секунд между морганиями, когда игрок далеко: случайно от X до Y. Чем ближе игрок, тем дольше.")]
        [SerializeField] private Vector2 m_BlinkInterval = new(4f, 11f);
        [Tooltip("Игрок ближе этого расстояния - глаз не моргает, м.")]
        [SerializeField, Min(0f)] private float m_NoBlinkDistance = 3f;
        [Tooltip("За сколько секунд веки закрываются.")]
        [SerializeField, Min(0.01f)] private float m_BlinkCloseSeconds = 0.08f;
        [Tooltip("За сколько секунд веки открываются обратно.")]
        [SerializeField, Min(0.01f)] private float m_BlinkOpenSeconds = 0.25f;

        private WallEyeGaze m_Gaze;
        private Quaternion m_EyeballRest;
        private Quaternion m_UpperLidRest;
        private Quaternion m_LowerLidRest;

        private bool m_IsOnScreen;
        private bool m_IsSeeing;
        private float m_SightTimer;
        private float m_Openness;
        private float m_BlinkDelay;
        private float m_BlinkTime = NoBlink;

        // Куда смотрит глаз в покое: прямо из стены.
        private Quaternion RestRotation => m_Eyeball.parent.rotation * m_EyeballRest;

        public void MethodInit()
        {
            if (m_Eyeball == null || m_EyeRenderer == null || m_UpperLid == null || m_LowerLid == null)
            {
                Debug.LogWarning($"[{nameof(WallEyeView)}] {name}: не назначены глазное яблоко, его рендерер или веки - " +
                                 "глаз не двигается.", this);
                return;
            }

            m_EyeballRest = m_Eyeball.localRotation;
            m_UpperLidRest = m_UpperLid.localRotation;
            m_LowerLidRest = m_LowerLid.localRotation;
            m_BlinkDelay = Random.Range(m_BlinkInterval.x, m_BlinkInterval.y);
            m_Gaze = new WallEyeGaze(m_MaxAngles, m_JumpAngle, m_TremorAngle, m_WanderSpeed, m_WanderPause);
            CalmDown();
        }

        public void MethodStart()
        {
        }

        public void CustomUpdate()
        {
            // На паузе время стоит - стоит и глаз.
            if (m_Gaze == null || !isActiveAndEnabled || Time.deltaTime <= 0f)
            {
                return;
            }

            if (!m_EyeRenderer.isVisible)
            {
                if (m_IsOnScreen)
                {
                    m_IsOnScreen = false;
                    CalmDown();
                }

                return;
            }

            m_IsOnScreen = true;

            var playerCamera = Camera.main;

            if (playerCamera == null)
            {
                return;
            }

            var toPlayer = playerCamera.transform.position - m_Eyeball.position;
            float distance = toPlayer.magnitude;

            UpdateSight(distance);
            UpdateGaze(toPlayer);
            UpdateLids(distance);
        }

        private void UpdateSight(float distance)
        {
            m_SightTimer -= Time.deltaTime;

            if (m_SightTimer > 0f)
            {
                return;
            }

            m_SightTimer = SightInterval;

            // Проверяется передняя точка глаза, а не центр: центр утоплен в стену.
            var front = m_Eyeball.position + RestRotation * Vector3.forward * m_EyeRenderer.bounds.extents.y;
            m_IsSeeing = distance <= m_SightDistance &&
                         !PlayerSightCheck.IsHiddenFromPlayer(front, transform, m_PlayerLocator?.PlayerTransform);
        }

        private void UpdateGaze(Vector3 toPlayer)
        {
            if (m_IsSeeing)
            {
                m_Gaze.Follow(Quaternion.Inverse(RestRotation) * toPlayer, Time.deltaTime);
            }
            else
            {
                m_Gaze.Wander(Time.deltaTime);
            }

            m_Eyeball.localRotation = m_EyeballRest * m_Gaze.Rotation;
        }

        private void UpdateLids(float distance)
        {
            float fullSeconds = m_IsSeeing ? m_OpenSeconds : m_CalmSeconds;
            float step = (1f - m_CalmOpenness) * Time.deltaTime / fullSeconds;
            m_Openness = Mathf.MoveTowards(m_Openness, m_IsSeeing ? 1f : m_CalmOpenness, step);
            SetLids(m_Openness * (1f - UpdateBlink(distance)));
        }

        /// <summary>
        /// Насколько веки сейчас закрыты морганием: 0 - не моргает, 1 - закрыты.
        /// </summary>
        private float UpdateBlink(float distance)
        {
            if (m_BlinkTime < 0f)
            {
                // Чем ближе игрок, тем медленнее идёт время до следующего моргания, а совсем рядом - стоит.
                m_BlinkDelay -= Time.deltaTime * Mathf.InverseLerp(m_NoBlinkDistance, m_SightDistance, distance);

                if (m_BlinkDelay > 0f)
                {
                    return 0f;
                }

                m_BlinkDelay = Random.Range(m_BlinkInterval.x, m_BlinkInterval.y);
                m_BlinkTime = 0f;
            }

            m_BlinkTime += Time.deltaTime;

            if (m_BlinkTime < m_BlinkCloseSeconds)
            {
                return Mathf.SmoothStep(0f, 1f, m_BlinkTime / m_BlinkCloseSeconds);
            }

            float opened = (m_BlinkTime - m_BlinkCloseSeconds) / m_BlinkOpenSeconds;

            if (opened >= 1f)
            {
                m_BlinkTime = NoBlink;
            }

            return Mathf.SmoothStep(1f, 0f, opened);
        }

        private void CalmDown()
        {
            m_IsSeeing = false;
            m_SightTimer = 0f;
            m_BlinkTime = NoBlink;
            m_Openness = m_CalmOpenness;
            SetLids(m_Openness);
        }

        private void SetLids(float openness)
        {
            float closed = 1f - openness;
            m_UpperLid.localRotation = m_UpperLidRest * Quaternion.AngleAxis(m_UpperClosedAngle * closed, Vector3.right);
            m_LowerLid.localRotation = m_LowerLidRest * Quaternion.AngleAxis(m_LowerClosedAngle * closed, Vector3.right);
        }
    }
}
