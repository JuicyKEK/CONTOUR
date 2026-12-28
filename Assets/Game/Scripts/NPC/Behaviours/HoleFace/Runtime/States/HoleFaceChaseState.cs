using Game.Scripts.NPC.Runtime.Core;
using Game.Scripts.NPC.Runtime.States;

namespace Game.Scripts.NPC.Behaviours.HoleFace
{
    /// <summary>
    /// Погоня HoleFace (подменяет стандартную Chase) - та же погоня, но со скоростью текущей ступени (HoleFaceEscalation).
    /// Терял игрока из виду, а увидел - тот смотрит на букет: подходит и осматривает его (HoleFaceChaseTruce).
    /// </summary>
    public class HoleFaceChaseState : NpcChaseState
    {
        private readonly HoleFaceEscalation m_Escalation;
        private readonly HoleFaceChaseTruce m_Truce;

        public HoleFaceChaseState(HoleFaceEscalation escalation, HoleFaceChaseTruce truce)
        {
            m_Escalation = escalation;
            m_Truce = truce;
        }

        public override void Enter(NpcBlackboard blackboard)
        {
            base.Enter(blackboard);
            NpcNavigation.SetSpeed(blackboard.Agent, m_Escalation.Current.ChaseSpeed);
            m_Truce.Begin();
        }

        public override NpcStateId? Tick(NpcBlackboard blackboard, float deltaTime)
        {
            return m_Truce.Tick(blackboard.CanSeePlayer, deltaTime)
                ? HoleFaceChaseTruce.Accept(blackboard)
                : base.Tick(blackboard, deltaTime);
        }
    }
}
