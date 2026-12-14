using Game.Scripts.NPC.Runtime.Interfaces;
using JuicyDI;
using JuicyDI.Attributes;
using UnityEngine;

namespace Game.Scripts.Scares
{
    /// <summary>
    /// Большая голова (StaringFaceAnimator) понемногу поворачивается, пока игрок поднимается по лестнице: стоит он не
    /// выше Start Point - голова как поставлена в сцене, дошёл до End Point - повёрнута на Turn Angle, между ними - на
    /// часть угла по высоте игрока. Спускается - голова так же возвращается.
    /// Поворачивается корень головы вокруг точки Pivot, поэтому глаза, челюсть, тряска, звуки и коллайдер (они считаются
    /// от корня) едут вместе с ней.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(400)]
    public class StaringFaceTurnView : MonoBehaviour, ISequence, IUpdateSequence
    {
        private const float MinTurnStep = 0.0001f;

        [Inject] private IPlayerLocator m_PlayerLocator;

        [Tooltip("На сколько градусов голова повёрнута, когда игрок поднялся до End Point. Оси - самого лица: X - кивок " +
                 "(плюс - подбородком к груди), Y - поворот вбок, Z - наклон к плечу.")]
        [SerializeField] private Vector3 m_TurnAngle = new(0f, 0f, 10f);

        [Tooltip("Как быстро голова догоняет подъём игрока: 1 - лениво (около трёх секунд), 5 - почти сразу.")]
        [SerializeField, Min(0.01f)] private float m_FollowSpeed = 2f;

        [Header("Точки в сцене")]
        [Tooltip("Точка, вокруг которой поворачивается голова.")]
        [SerializeField] private Transform m_Pivot;

        [Tooltip("Высота, с которой голова начинает поворачиваться (площадка 5 этажа). Важна только высота точки.")]
        [SerializeField] private Transform m_StartPoint;

        [Tooltip("Высота, на которой голова повёрнута полностью (площадка 6 этажа). Важна только высота точки.")]
        [SerializeField] private Transform m_EndPoint;

        private Vector3 m_RestPosition;
        private Quaternion m_RestRotation;
        private Vector3 m_AppliedAngle;
        private float m_Turn;

        public void MethodInit()
        {
            m_RestPosition = transform.position;
            m_RestRotation = transform.rotation;
        }

        public void MethodStart()
        {
            // Загрузились уже наверху - голова сразу повёрнута, а не доворачивается на глазах.
            m_Turn = GetClimb();
            ApplyTurn();
        }

        public void CustomUpdate()
        {
            var climb = GetClimb();

            // Доворачивать нечего - голову не двигаем: на ней тяжёлый коллайдер, зря пересчитывать его не нужно.
            if (Mathf.Abs(climb - m_Turn) < MinTurnStep && m_AppliedAngle == m_TurnAngle)
            {
                return;
            }

            m_Turn = Mathf.Lerp(m_Turn, climb, 1f - Mathf.Exp(-m_FollowSpeed * Time.deltaTime));
            ApplyTurn();
        }

        /// <summary>Какую часть подъёма игрок прошёл, 0..1.</summary>
        private float GetClimb()
        {
            var player = m_PlayerLocator.PlayerTransform;

            return player != null
                ? Mathf.InverseLerp(m_StartPoint.position.y, m_EndPoint.position.y, player.position.y)
                : 0f;
        }

        private void ApplyTurn()
        {
            m_AppliedAngle = m_TurnAngle;

            var rotation = m_RestRotation * Quaternion.Slerp(Quaternion.identity, Quaternion.Euler(m_TurnAngle), m_Turn);
            var offset = Quaternion.Inverse(m_RestRotation) * (m_RestPosition - m_Pivot.position);
            transform.SetPositionAndRotation(m_Pivot.position + rotation * offset, rotation);
        }
    }
}
