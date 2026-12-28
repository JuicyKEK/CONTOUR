using Game.Scripts.NPC.Runtime.Core;
using Game.Scripts.NPC.Runtime.Interfaces;
using Game.Scripts.NPC.Runtime.States;

namespace Game.Scripts.NPC.Behaviours.HoleFace
{
    /// <summary>
    /// Обход HoleFace (подменяет стандартный Patrol): увидел игрока, который не проходит проверку (не смотрит на букет), -
    /// останавливается и даёт ему время (Notice); игрок смотрит на букет - обход продолжается. Не видит игрока, но услышал
    /// его - бежит на звук (GoToLastSeen). Агрессивный (погоня ещё не снята) - как стандартный обход.
    /// Куда идти - решает HoleFaceProwl: держится неподалёку от игрока, время от времени проходит на виду у него и подходит к
    /// нему.
    /// </summary>
    public class HoleFacePatrolState : NpcPatrolState
    {
        private readonly INpcPlayerCheck m_Check;
        private readonly INpcHearing m_Hearing;
        private readonly HoleFaceProwl m_Prowl;

        public HoleFacePatrolState(INpcPlayerCheck check, INpcHearing hearing, HoleFaceProwl prowl)
        {
            m_Check = check;
            m_Hearing = hearing;
            m_Prowl = prowl;
        }

        public override NpcStateId? Tick(NpcBlackboard blackboard, float deltaTime)
        {
            var next = base.Tick(blackboard, deltaTime);

            if (next.HasValue || blackboard.PlayerTransform == null)
            {
                return next;
            }

            bool isOutdated = m_Prowl.Tick(blackboard.CanSeePlayer, blackboard.DistanceToPlayer, deltaTime);

            if (isOutdated && !IsDwelling)
            {
                SelectAgain(blackboard);
            }

            return null;
        }

        protected override NpcStateId? ReactToPlayer(NpcBlackboard blackboard)
        {
            if (blackboard.IsAggressive)
            {
                return base.ReactToPlayer(blackboard);
            }

            if (blackboard.CanSeePlayer)
            {
                return m_Check.IsMet ? null : NpcStateId.Notice;
            }

            return NpcPlayerCheckReaction.OnPlayerHeard(blackboard, m_Hearing);
        }

        protected override NpcPatrolTarget SelectNext(NpcBlackboard blackboard, int defaultNext)
        {
            return blackboard.PlayerTransform != null ? m_Prowl.SelectNext(defaultNext) : base.SelectNext(blackboard, defaultNext);
        }
    }
}
