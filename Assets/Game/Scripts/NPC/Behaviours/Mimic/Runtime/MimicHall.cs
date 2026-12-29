using Game.Scripts.NPC.Runtime.Controllers;
using Game.Scripts.NPC.Runtime.Core;
using UnityEngine;
using UnityEngine.AI;

namespace Game.Scripts.NPC.Behaviours.Mimic
{
    /// <summary>
    /// Зал мимика (Search Area у NpcController): дальше него он не ходит и того, кто снаружи, не замечает. Зал не задан - везде
    /// как в зале.
    /// </summary>
    public sealed class MimicHall
    {
        private const int WalkPointAttempts = 6;
        // Точка на полу может лежать ровно на нижней грани коробки зала.
        private const float FloorOffset = 0.3f;

        private readonly NpcSearchArea m_Area;

        public MimicHall(NpcSearchArea area)
        {
            m_Area = area;
        }

        public bool Contains(Vector3 floorPoint)
        {
            if (m_Area == null)
            {
                return true;
            }

            foreach (var area in m_Area.Colliders)
            {
                if (area.enabled && NpcZoneUtility.IsInside(area, floorPoint + Vector3.up * FloorOffset))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Случайное место зала не ближе minDistance; все попытки ближе - самое далёкое из них.
        /// </summary>
        /// <param name="wallGap">Ближе этого к краю NavMesh точки не берутся.</param>
        public bool TryGetWalkPoint(NavMeshAgent agent, float minDistance, float wallGap, out Vector3 point)
        {
            point = agent.transform.position;
            float farthest = 0f;

            for (int attempt = 0; attempt < WalkPointAttempts && farthest < minDistance; attempt++)
            {
                if (!TryGetPoint(agent, minDistance, out var candidate) || IsAtWall(agent, candidate, wallGap))
                {
                    continue;
                }

                float distance = Vector3.Distance(agent.transform.position, candidate);

                if (distance > farthest)
                {
                    farthest = distance;
                    point = candidate;
                }
            }

            return farthest > 0f;
        }

        private static bool IsAtWall(NavMeshAgent agent, Vector3 point, float wallGap)
        {
            var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };
            return NavMesh.FindClosestEdge(point, out var edge, filter) && edge.distance < wallGap;
        }

        private bool TryGetPoint(NavMeshAgent agent, float minDistance, out Vector3 point)
        {
            return m_Area != null
                ? NpcZoneUtility.TryGetRandomPointInAreas(agent, m_Area.Colliders, out point)
                : NpcNavigation.TryGetRandomReachablePoint(agent, agent.transform.position, minDistance * 2f, minDistance, null, out point);
        }
    }
}
