using Game.Scripts.NPC.Runtime.Controllers;
using UnityEngine;
using UnityEngine.AI;

namespace Game.Scripts.NPC.Runtime.Core
{
    /// <summary>
    /// Проход бота по обычной связи NavMesh (NavMeshLink без NpcClimbLink - например вход из подъезда в ЖК) своим ходом
    /// (NpcController, галочка Walk Nav Mesh Links). Сам агент такую связь проходит рывком - примерно в 2,35 раза быстрее
    /// своей скорости, без разгона. Здесь агент по связи сам не идёт: бот идёт от места, где агент встал на связь, к её
    /// концу со скоростью агента (с той, с которой подошёл, разгон - ускорением агента), лицом по ходу; аниматор получает
    /// эту скорость - шаг или бег, как по полу. В конце связи агент идёт дальше по пути с той же скоростью. Пока бот идёт
    /// по связи, состояние поведения не тикает. Агента перенесли или выключили - проход кончается.
    /// </summary>
    public sealed class NpcNavMeshLinkWalk
    {
        private const float FinishSampleDistance = 0.6f;

        private Vector3 m_End;
        private float m_Speed;
        private float m_ArriveSpeed;
        private int m_EndFrame = -1;

        public bool IsActive { get; private set; }

        /// <summary>
        /// Бот идёт по связи сам - или в этом кадре дошёл до её конца (скорость агента в этом кадре ещё 0).
        /// </summary>
        public bool IsMoving => IsActive || Time.frameCount == m_EndFrame;

        /// <summary>С какой скоростью (м/с) бот сейчас идёт по связи - для аниматора и шагов.</summary>
        public float MoveSpeed => IsMoving ? m_Speed : 0f;

        /// <summary>
        /// По обычным связям агент сам не идёт; встал на такую связь - начать проход. true - начался.
        /// </summary>
        public bool TryStart(NpcBlackboard blackboard)
        {
            var agent = blackboard.Agent;

            if (!NpcNavigation.IsReady(agent))
            {
                return false;
            }

            agent.autoTraverseOffMeshLink = false;

            if (!agent.isOnOffMeshLink)
            {
                // Скорость подхода: в кадре, где агент встал на связь, его скорость уже 0.
                m_ArriveSpeed = Flat(agent.velocity).magnitude;
                return false;
            }

            // Связь перелезания - не эта: её проходит анимация перелезания (NpcClimbLinkTraversal).
            var data = agent.currentOffMeshLinkData;

            if (!data.valid || data.owner is Component owner && owner.GetComponent<NpcClimbLink>() != null ||
                blackboard.Controller.IsPosed)
            {
                return false;
            }

            m_End = data.endPos + Vector3.up * agent.baseOffset;
            m_Speed = Mathf.Min(m_ArriveSpeed, agent.speed);
            IsActive = true;
            blackboard.Controller.LogDebug("идёт по связи NavMesh");
            return true;
        }

        public void Tick(NpcBlackboard blackboard, float deltaTime)
        {
            if (!IsActive)
            {
                return;
            }

            var agent = blackboard.Agent;

            if (!NpcNavigation.IsReady(agent) || !agent.isOnOffMeshLink)
            {
                IsActive = false;
                return;
            }

            var self = blackboard.Self;
            var direction = Flat(m_End - self.position);
            m_Speed = Mathf.MoveTowards(m_Speed, agent.speed, agent.acceleration * deltaTime);
            var position = Vector3.MoveTowards(self.position, m_End, m_Speed * deltaTime);
            var rotation = direction.sqrMagnitude > 1e-6f
                ? Quaternion.RotateTowards(self.rotation, Quaternion.LookRotation(direction), agent.angularSpeed * deltaTime)
                : self.rotation;
            self.SetPositionAndRotation(position, rotation);

            if ((position - m_End).sqrMagnitude > 1e-6f)
            {
                return;
            }

            IsActive = false;
            m_EndFrame = Time.frameCount;
            agent.CompleteOffMeshLink();

            // Дальше по пути - с той же скоростью, а не с места.
            if (direction.sqrMagnitude > 1e-6f)
            {
                agent.velocity = direction.normalized * m_Speed;
            }

            blackboard.Controller.LogDebug("прошёл связь NavMesh");
        }

        /// <summary>
        /// Прервать проход по связи там, где бот стоит: агент сходит со связи на ближайшее место NavMesh (нет рядом -
        /// на ближний конец связи), бот стоит.
        /// </summary>
        public void Finish(NpcBlackboard blackboard)
        {
            if (!IsActive)
            {
                return;
            }

            IsActive = false;
            m_Speed = 0f;
            var agent = blackboard.Agent;

            if (!NpcNavigation.IsReady(agent))
            {
                return;
            }

            var position = blackboard.Self.position;

            if (NavMesh.SamplePosition(position, out var hit, FinishSampleDistance, agent.areaMask))
            {
                agent.Warp(hit.position);
            }
            else if (agent.isOnOffMeshLink)
            {
                var data = agent.currentOffMeshLinkData;
                agent.Warp((position - data.startPos).sqrMagnitude <= (position - data.endPos).sqrMagnitude ? data.startPos : data.endPos);
            }

            if (agent.isOnOffMeshLink)
            {
                agent.CompleteOffMeshLink();
            }

            agent.velocity = Vector3.zero;
            blackboard.Controller.LogDebug("проход по связи NavMesh прерван");
        }

        private static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v;
        }
    }
}
