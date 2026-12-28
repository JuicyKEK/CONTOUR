using Game.Scripts.NPC.Runtime.Core;
using Game.Scripts.NPC.Runtime.Interfaces;
using Game.Scripts.NPC.Runtime.States;

namespace Game.Scripts.NPC.Behaviours.HoleFace
{
    /// <summary>
    /// HoleFace бежит туда, где видел игрока последним (подменяет GoToLastSeen) - как любой бот, но после погони: увидел
    /// игрока, и тот смотрит на букет, - не проходит мимо, а подходит и осматривает его (HoleFaceChaseTruce).
    /// </summary>
    public class HoleFaceGoToLastSeenState : NpcGoToLastSeenState
    {
        private readonly HoleFaceChaseTruce m_Truce;

        public HoleFaceGoToLastSeenState(HoleFaceChaseTruce truce, INpcPlayerCheck check, NpcPace pace, float lookAroundSeconds,
            float lookAroundAngle, float lookAroundPeriod, string lookAroundKey, NpcStateId afterLookAround)
            : base(check, pace, lookAroundSeconds, lookAroundAngle, lookAroundPeriod, lookAroundKey, afterLookAround)
        {
            m_Truce = truce;
        }

        public override NpcStateId? Tick(NpcBlackboard blackboard, float deltaTime)
        {
            return m_Truce.Tick(blackboard.CanSeePlayer, deltaTime)
                ? HoleFaceChaseTruce.Accept(blackboard)
                : base.Tick(blackboard, deltaTime);
        }
    }
}
