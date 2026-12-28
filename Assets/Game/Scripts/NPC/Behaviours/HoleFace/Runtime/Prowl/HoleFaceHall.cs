using Game.Scripts.NPC.Runtime.Core;
using UnityEngine;
using UnityEngine.AI;

namespace Game.Scripts.NPC.Behaviours.HoleFace
{
    /// <summary>
    /// Зал по NavMesh, зрению и маршруту бота.
    /// </summary>
    public sealed class HoleFaceHall : IHoleFaceHall
    {
        // В каком радиусе (м) от места искать пол. Меньше высоты полки: верх стеллажа - тоже NavMesh.
        private const float SampleDistance = 1f;

        private readonly NpcBlackboard m_Blackboard;
        private readonly NpcPathMeter m_PathMeter = new();

        public HoleFaceHall(NpcBlackboard blackboard)
        {
            m_Blackboard = blackboard;
        }

        public Vector3 Bot => m_Blackboard.Self.position;
        public Vector3 BotForward => m_Blackboard.Self.forward;
        public Vector3 Player => m_Blackboard.PlayerTransform.position;
        public int RouteCount => m_Blackboard.PatrolRoute.Points.Count;

        public Vector3 GetRoutePoint(int index)
        {
            var point = m_Blackboard.PatrolRoute.Points[index].Point;
            return point != null ? point.position : Bot;
        }

        public bool TryGetPlace(Vector3 point, out Vector3 place)
        {
            place = point;
            var agent = m_Blackboard.Agent;

            if (agent == null)
            {
                return false;
            }

            // Пол в зале ровный: место ищется на высоте бота, где бы ни был центр игрока.
            point.y = Bot.y;
            var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };

            if (!NavMesh.SamplePosition(point, out var hit, SampleDistance, filter))
            {
                return false;
            }

            place = hit.position;
            return true;
        }

        public bool TryMeasurePath(Vector3 place, out float length, out float playerGap)
        {
            bool isReachable = m_PathMeter.TryMeasure(m_Blackboard.Agent, Bot, place, out length);
            playerGap = isReachable ? m_PathMeter.GetGap(Player) : 0f;
            return isReachable;
        }

        public bool CanSeePlayerFrom(Vector3 place)
        {
            return m_Blackboard.Controller.CanSeePlayerFrom(place);
        }
    }
}
