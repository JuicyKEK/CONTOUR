using Game.Scripts.NPC.Runtime.Core;
using Game.Scripts.NPC.Runtime.Interfaces;
using Game.Scripts.NPC.Runtime.States;

namespace Game.Scripts.NPC.Behaviours.HoleFace
{
    /// <summary>
    /// Обход HoleFace (подменяет стандартный Patrol): увидел игрока, который не проходит проверку (не смотрит на букет), -
    /// останавливается и даёт ему время (Notice); игрок смотрит на букет - обход продолжается. Агрессивный (погоня ещё не
    /// снята) - как стандартный обход.
    /// </summary>
    public class HoleFacePatrolState : NpcPatrolState
    {
        private readonly INpcPlayerCheck m_Check;

        public HoleFacePatrolState(INpcPlayerCheck check)
        {
            m_Check = check;
        }

        protected override NpcStateId? ReactToPlayer(NpcBlackboard blackboard)
        {
            if (blackboard.IsAggressive)
            {
                return base.ReactToPlayer(blackboard);
            }

            return blackboard.CanSeePlayer && !m_Check.IsMet ? NpcStateId.Notice : null;
        }
    }
}
