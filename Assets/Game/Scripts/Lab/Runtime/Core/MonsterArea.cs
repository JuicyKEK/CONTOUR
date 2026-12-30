using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace Game.Scripts.Lab.Core
{
    /// <summary>
    /// Монстры внутри коробки на полу: кто в ней сейчас и как вывести их за край, не сбивая с пути.
    /// </summary>
    public static class MonsterArea
    {
        private const float HeightMargin = 1f;
        private const float ExitDistance = 0.6f;
        private const float ExitSearch = 0.8f;

        /// <summary>
        /// Сложить в список монстров, стоящих в коробке. Коробка - в осях area, margin - запас в стороны, м.
        /// </summary>
        public static bool Find(Transform area, Vector3 center, Vector3 size, float margin, List<NavMeshAgent> result)
        {
            result.Clear();

            foreach (var agent in Object.FindObjectsByType<NavMeshAgent>(FindObjectsSortMode.None))
            {
                if (!agent.enabled)
                {
                    continue;
                }

                var local = area.InverseTransformPoint(agent.transform.position) - center;

                if (Mathf.Abs(local.x) <= size.x * 0.5f + margin
                    && Mathf.Abs(local.z) <= size.z * 0.5f + margin
                    && Mathf.Abs(local.y) <= size.y * 0.5f + HeightMargin)
                {
                    result.Add(agent);
                }
            }

            return result.Count > 0;
        }

        /// <summary>
        /// Поставить монстра на ближайший пол за краем коробки. Куда он шёл, он помнит.
        /// </summary>
        public static bool MoveOut(NavMeshAgent agent, Transform area, Vector3 center, Vector3 size)
        {
            var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };
            var local = area.InverseTransformPoint(agent.transform.position) - center;
            var half = size * 0.5f + new Vector3(1f, 0f, 1f) * (ExitDistance + agent.radius);
            var exits = new[]
            {
                new Vector3(half.x, 0f, local.z), new Vector3(-half.x, 0f, local.z),
                new Vector3(local.x, 0f, half.z), new Vector3(local.x, 0f, -half.z)
            };

            var best = Vector3.zero;
            float bestDistance = float.MaxValue;

            foreach (var exit in exits)
            {
                if (!NavMesh.SamplePosition(area.TransformPoint(center + exit), out var hit, ExitSearch, filter))
                {
                    continue;
                }

                float distance = (hit.position - agent.transform.position).sqrMagnitude;

                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = hit.position;
                }
            }

            if (bestDistance == float.MaxValue)
            {
                return false;
            }

            bool hadPath = agent.isOnNavMesh && (agent.hasPath || agent.pathPending);
            var destination = hadPath ? agent.destination : best;
            agent.Warp(best);

            if (hadPath && agent.isOnNavMesh)
            {
                agent.SetDestination(destination);
            }

            return true;
        }
    }
}
