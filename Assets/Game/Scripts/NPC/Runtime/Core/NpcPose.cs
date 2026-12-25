using UnityEngine;
using UnityEngine.AI;

namespace Game.Scripts.NPC.Runtime.Core
{
    /// <summary>
    /// Поза бота: модель стоит точно в заданном месте, в том числе вне NavMesh (в ванне, на стуле, вплотную к раковине), а
    /// агент остаётся на ближайшем месте NavMesh и модель не двигает, пока поза не снята. В позу и из неё - плавно.
    /// </summary>
    public sealed class NpcPose
    {
        /// <summary>За сколько секунд бот плавно входит в позу и выходит из неё.</summary>
        public const float BlendSeconds = 0.35f;

        // Бот уже почти в позе (дошёл до точки перед дверью): не дальше этого (м) и не больше этого (градусов).
        private const float NearDistance = 0.3f;
        private const float NearDegrees = 20f;

        private readonly Transform m_Self;
        private readonly NavMeshAgent m_Agent;

        private bool m_IsReturning;
        private float m_BlendDuration = BlendSeconds;
        private float m_Blend = 1f;
        private Vector3 m_FromPosition;
        private Quaternion m_FromRotation;
        private Vector3 m_ToPosition;
        private Quaternion m_ToRotation;

        public NpcPose(Transform self, NavMeshAgent agent)
        {
            m_Self = self;
            m_Agent = agent;
        }

        /// <summary>Бот стоит в позе или плавно в неё входит/из неё выходит.</summary>
        public bool IsPosed { get; private set; }

        /// <summary>Бот в позе, и её не снимают.</summary>
        public bool IsHeld => IsPosed && !m_IsReturning;

        /// <summary>
        /// Встать точно в точку, повернувшись, как она (по горизонтали), - плавно, за BlendSeconds.
        /// </summary>
        public void Set(Transform point)
        {
            Set(point.position, Quaternion.Euler(0f, point.eulerAngles.y, 0f), BlendSeconds);
        }

        public void Set(Vector3 position, Quaternion rotation, float blendSeconds)
        {
            if (m_Agent != null)
            {
                m_Agent.updatePosition = false;
                m_Agent.updateRotation = false;
            }

            IsPosed = true;
            m_IsReturning = false;
            m_FromPosition = m_Self.position;
            m_FromRotation = m_Self.rotation;
            m_ToPosition = position;
            m_ToRotation = rotation;
            m_BlendDuration = blendSeconds;
            m_Blend = 0f;

            // Без перехода - бот сразу стоит в точке.
            if (blendSeconds <= 0f)
            {
                m_Self.SetPositionAndRotation(position, rotation);
                m_Blend = 1f;
            }
        }

        /// <summary>
        /// Снять позу: модель плавно возвращается на ближайшее место NavMesh, потом агент снова её водит.
        /// </summary>
        public void Clear()
        {
            if (!IsHeld)
            {
                return;
            }

            // Агент всё это время стоял на ближайшем к точке месте NavMesh (а не за стеной) - туда и возвращаемся.
            var target = m_Self.position;

            if (m_Agent != null && NpcNavigation.IsReady(m_Agent))
            {
                target = m_Agent.nextPosition;
            }
            else if (NavMesh.SamplePosition(m_Self.position, out var hit, 2f, NavMesh.AllAreas))
            {
                target = hit.position;
            }

            m_IsReturning = true;
            m_FromPosition = m_Self.position;
            m_FromRotation = m_Self.rotation;
            m_ToPosition = target;
            m_ToRotation = m_Self.rotation;
            m_BlendDuration = BlendSeconds;
            m_Blend = 0f;
        }

        /// <summary>
        /// Позы больше нет, и возвращаться не нужно: бота сразу ставят в другое место.
        /// </summary>
        public void Drop()
        {
            IsPosed = false;
            m_IsReturning = false;
        }

        /// <summary>
        /// Бот стоит не дальше NearDistance и повёрнут не больше чем на NearDegrees от этой позы.
        /// </summary>
        public bool IsNear(Vector3 position, Quaternion rotation)
        {
            var offset = position - m_Self.position;
            offset.y = 0f;
            float yaw = Mathf.Abs(Mathf.DeltaAngle(m_Self.eulerAngles.y, rotation.eulerAngles.y));
            return offset.magnitude <= NearDistance && yaw <= NearDegrees;
        }

        public void Tick(float deltaTime)
        {
            if (!IsPosed || m_Blend >= 1f && !m_IsReturning)
            {
                return;
            }

            m_Blend = Mathf.Min(1f, m_Blend + deltaTime / Mathf.Max(0.01f, m_BlendDuration));
            float t = Mathf.SmoothStep(0f, 1f, m_Blend);
            m_Self.SetPositionAndRotation(Vector3.Lerp(m_FromPosition, m_ToPosition, t),
                Quaternion.Slerp(m_FromRotation, m_ToRotation, t));

            if (!m_IsReturning || m_Blend < 1f)
            {
                return;
            }

            Drop();
            ReturnToAgent();
        }

        private void ReturnToAgent()
        {
            if (m_Agent == null)
            {
                return;
            }

            // Warp сбрасывает путь агента, а у бота уже может быть новая цель (MoveTo, точка поиска) - её сохраняем.
            bool hadPath = m_Agent.isOnNavMesh && (m_Agent.hasPath || m_Agent.pathPending);
            var destination = m_Agent.destination;

            if (m_Agent.isOnNavMesh || NavMesh.SamplePosition(m_ToPosition, out _, 0.5f, m_Agent.areaMask))
            {
                m_Agent.Warp(m_ToPosition);
            }

            m_Agent.updatePosition = true;
            m_Agent.updateRotation = true;

            if (hadPath && m_Agent.isOnNavMesh)
            {
                m_Agent.SetDestination(destination);
            }
        }
    }
}
