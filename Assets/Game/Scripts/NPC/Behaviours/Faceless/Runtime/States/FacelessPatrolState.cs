using Game.Scripts.NPC.Runtime.Core;
using Game.Scripts.NPC.Runtime.States;

namespace Game.Scripts.NPC.Behaviours.Faceless
{
    /// <summary>
    /// Ходит по своему кольцу (подменяет Patrol). Самого игрока не замечает; игрок засмотрелся на лицо - предупреждает.
    /// </summary>
    public class FacelessPatrolState : NpcPatrolState
    {
        private readonly FacelessGaze m_Gaze;

        public FacelessPatrolState(FacelessGaze gaze)
        {
            m_Gaze = gaze;
        }

        protected override NpcStateId? ReactToPlayer(NpcBlackboard blackboard)
        {
            return m_Gaze.IsWarning ? NpcStateId.Notice : null;
        }
    }
}
