using Game.Scripts.NPC.Behaviours.Common;
using Game.Scripts.NPC.Runtime.Core;
using Game.Scripts.NPC.Runtime.States;

namespace Game.Scripts.NPC.Behaviours.Faceless
{
    /// <summary>
    /// Возвращается на своё место после погони (подменяет MoveTo). По пути его тоже можно разозлить взглядом - тогда место
    /// остаётся за ним, и он вернётся позже.
    /// </summary>
    public class FacelessReturnState : NpcMoveToState
    {
        private readonly FacelessGaze m_Gaze;
        private readonly NpcHome m_Home;

        public FacelessReturnState(FacelessGaze gaze, NpcHome home)
        {
            m_Gaze = gaze;
            m_Home = home;
        }

        public override NpcStateId? Tick(NpcBlackboard blackboard, float deltaTime)
        {
            if (m_Gaze.IsWarning)
            {
                return NpcStateId.Notice;
            }

            var next = base.Tick(blackboard, deltaTime);

            if (next == NpcStateId.Idle)
            {
                m_Home.Arrive();
            }

            return next;
        }
    }
}
