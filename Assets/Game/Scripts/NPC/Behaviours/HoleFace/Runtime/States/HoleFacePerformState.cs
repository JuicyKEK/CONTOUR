using Game.Scripts.NPC.Runtime.Core;
using Game.Scripts.NPC.Runtime.Interfaces;
using Game.Scripts.NPC.Runtime.States;

namespace Game.Scripts.NPC.Behaviours.HoleFace
{
    /// <summary>
    /// Действие HoleFace на месте (подменяет Perform). Осматривается по сторонам там, где потерял игрока, - как любой бот с
    /// проверкой игрока, но после погони: увидел игрока, и тот смотрит на букет, - подходит и осматривает его
    /// (HoleFaceChaseTruce).
    /// </summary>
    public class HoleFacePerformState : NpcAlertPerformState
    {
        private readonly HoleFaceChaseTruce m_Truce;
        private readonly string m_LookAroundKey;

        public HoleFacePerformState(HoleFaceChaseTruce truce, INpcPlayerCheck check, string lookAroundKey, INpcHearing hearing)
            : base(check, lookAroundKey, hearing)
        {
            m_Truce = truce;
            m_LookAroundKey = lookAroundKey;
        }

        public override NpcStateId? Tick(NpcBlackboard blackboard, float deltaTime)
        {
            return blackboard.PerformKey == m_LookAroundKey && m_Truce.Tick(blackboard.CanSeePlayer, deltaTime)
                ? HoleFaceChaseTruce.Accept(blackboard)
                : base.Tick(blackboard, deltaTime);
        }
    }
}
