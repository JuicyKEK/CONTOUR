using Game.Scripts.NPC.Runtime.Core;
using UnityEngine;
using UnityEngine.AI;

namespace Game.Scripts.NPC.Behaviours.ChainedSuit
{
    /// <summary>Ходьба ChainedSuit: цель - не дальше привязи, на навигационной сетке.</summary>
    public static class ChainedSuitMove
    {
        // Цель сдвинулась больше чем на столько метров - путь строится заново.
        private const float RepathDistance = 0.3f;
        private const float SampleDistance = 1.5f;

        /// <summary>Идти к target со скоростью speed; на привязи - не дальше её края.</summary>
        public static void GoTo(NpcBlackboard blackboard, ChainedSuitMind mind, Vector3 target, float speed)
        {
            var agent = blackboard.Agent;

            if (!NpcNavigation.IsReady(agent))
            {
                return;
            }

            var destination = mind.Bonds.Clamp(target);

            if (NavMesh.SamplePosition(destination, out var hit, SampleDistance, agent.areaMask))
            {
                destination = hit.position;
            }

            NpcNavigation.SetSpeed(agent, speed);
            NpcNavigation.SetStopped(agent, false);

            if (!agent.hasPath || (agent.destination - destination).sqrMagnitude > RepathDistance * RepathDistance)
            {
                NpcNavigation.TrySetDestination(agent, destination);
            }
        }

        /// <summary>Дошёл до цели или упёрся в край привязи.</summary>
        public static bool HasArrived(NpcBlackboard blackboard, ChainedSuitMind mind, Vector3 target)
        {
            if (NpcNavigation.HasArrived(blackboard.Agent, 0.3f))
            {
                return true;
            }

            return mind.Bonds.Room(target) < 0f && mind.Bonds.Room(mind.Self.position) <= mind.Settings.LeashEdgeMargin;
        }
    }
}
