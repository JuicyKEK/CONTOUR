using Game.Scripts.NPC.Runtime.Core;
using Game.Scripts.NPC.Runtime.States;

namespace Game.Scripts.NPC.Behaviours.HoleFace
{
    /// <summary>
    /// Погоня HoleFace (подменяет стандартную Chase) - та же погоня, но со скоростью текущей ступени (HoleFaceEscalation).
    /// </summary>
    public class HoleFaceChaseState : NpcChaseState
    {
        private readonly HoleFaceEscalation m_Escalation;

        public HoleFaceChaseState(HoleFaceEscalation escalation)
        {
            m_Escalation = escalation;
        }

        public override void Enter(NpcBlackboard blackboard)
        {
            base.Enter(blackboard);
            NpcNavigation.SetSpeed(blackboard.Agent, m_Escalation.Current.ChaseSpeed);
        }
    }
}
