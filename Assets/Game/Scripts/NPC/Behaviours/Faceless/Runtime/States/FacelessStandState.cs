using Game.Scripts.NPC.Behaviours.Common;
using Game.Scripts.NPC.Runtime.Core;
using Game.Scripts.NPC.Runtime.States;

namespace Game.Scripts.NPC.Behaviours.Faceless
{
    /// <summary>
    /// Стоит неподвижно (подменяет Idle). Игрок засмотрелся на лицо - предупреждает. Ушёл с места в погоне - идёт обратно. Тот,
    /// кто ходит по кольцу, здесь не задерживается: его спокойное состояние - обход.
    /// </summary>
    public class FacelessStandState : NpcIdleState
    {
        private readonly FacelessGaze m_Gaze;
        private readonly NpcHome m_Home;

        public FacelessStandState(FacelessGaze gaze, NpcHome home)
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

            if (blackboard.CalmState != Id)
            {
                return blackboard.CalmState;
            }

            if (!m_Home.IsAway)
            {
                return null;
            }

            m_Home.SetAsMoveTarget(blackboard);
            return NpcStateId.MoveTo;
        }
    }
}
