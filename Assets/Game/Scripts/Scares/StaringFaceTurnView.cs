using Game.Scripts.NPC.Runtime.Interfaces;
using JuicyDI;
using JuicyDI.Attributes;
using UnityEngine;

namespace Game.Scripts.Scares
{
    /// <summary>
    /// Большая голова (StaringFaceAnimator) слегка наклоняется лицом в сторону игрока, где бы он ни стоял, и плавно
    /// следует за ним - не дальше Max Tilt Angle от положения, в котором она поставлена в сцене. Игрок дальше Follow
    /// Distance - голова плавно возвращается в это положение.
    /// Наклоняется корень головы вокруг точки Pivot, поэтому глаза, челюсть, тряска, звуки и коллайдер (они считаются
    /// от корня) едут вместе с ней.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(400)]
    public class StaringFaceTurnView : MonoBehaviour, ISequence, IUpdateSequence
    {
        private const float PlayerEyeHeight = 1.6f;
        private const float MinTiltStep = 0.01f;

        [Inject] private IPlayerLocator m_PlayerLocator;

        [Header("Наклон к игроку")]
        [Tooltip("Максимальный угол наклона в сторону игрока, градусы. 0 - голова не двигается. Можно менять в Play.")]
        [SerializeField, Range(0f, 45f)] private float m_MaxTiltAngle = 10f;

        [Tooltip("Плавность: примерно за сколько секунд голова догоняет игрока. Больше - ленивее.")]
        [SerializeField, Min(0f)] private float m_TiltTime = 0.7f;

        [Tooltip("Если игрок дальше от головы, метры, она возвращается в исходное положение.")]
        [SerializeField, Min(0f)] private float m_FollowDistance = 12f;

        [Tooltip("Точка, вокруг которой наклоняется голова (её середина).")]
        [SerializeField] private Transform m_Pivot;

        private Vector3 m_RestPosition;
        private Quaternion m_RestRotation;

        // Наклон - ось, умноженная на угол в градусах (в мировых осях).
        private Vector3 m_Tilt;
        private Vector3 m_TiltVelocity;
        private Vector3 m_AppliedTilt;

        public void MethodInit()
        {
            m_RestPosition = transform.position;
            m_RestRotation = transform.rotation;
        }

        public void MethodStart()
        {
            // Загрузились рядом с головой - она сразу смотрит на игрока, а не доворачивается на глазах.
            m_Tilt = GetTargetTilt();
            ApplyTilt();
        }

        public void CustomUpdate()
        {
            // На паузе время стоит - стоит и голова.
            if (Time.deltaTime <= 0f)
            {
                return;
            }

            m_Tilt = Vector3.SmoothDamp(m_Tilt, GetTargetTilt(), ref m_TiltVelocity, m_TiltTime);

            // Доворачивать нечего - голову не двигаем: на ней тяжёлый коллайдер, зря пересчитывать его не нужно.
            if ((m_Tilt - m_AppliedTilt).sqrMagnitude < MinTiltStep * MinTiltStep)
            {
                return;
            }

            ApplyTilt();
        }

        private Vector3 GetTargetTilt()
        {
            var player = m_PlayerLocator.PlayerTransform;

            if (player == null)
            {
                return Vector3.zero;
            }

            var toPlayer = player.position + Vector3.up * PlayerEyeHeight - m_Pivot.position;

            if (toPlayer.sqrMagnitude > m_FollowDistance * m_FollowDistance)
            {
                return Vector3.zero;
            }

            var forward = m_RestRotation * Vector3.forward;
            var axis = Vector3.Cross(forward, toPlayer).normalized;

            return axis * Mathf.Min(Vector3.Angle(forward, toPlayer), m_MaxTiltAngle);
        }

        private void ApplyTilt()
        {
            m_AppliedTilt = m_Tilt;

            var turn = Quaternion.AngleAxis(m_Tilt.magnitude, m_Tilt);
            var offset = m_RestPosition - m_Pivot.position;
            transform.SetPositionAndRotation(m_Pivot.position + turn * offset, turn * m_RestRotation);
        }
    }
}
