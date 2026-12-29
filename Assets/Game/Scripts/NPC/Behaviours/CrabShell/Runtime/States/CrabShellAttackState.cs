using Game.Scripts.NPC.Runtime.Core;
using Game.Scripts.NPC.Runtime.Data;
using Game.Scripts.NPC.Runtime.States;

namespace Game.Scripts.NPC.Behaviours.CrabShell
{
    /// <summary>
    /// Атака - штатная (убийство). Перед тем как схватить, бот переходит вокруг игрока туда, где перед ним хватает свободного пола
    /// под клип убийства (CrabShellKillRoom).
    /// </summary>
    public sealed class CrabShellAttackState : NpcAttackState
    {
        private readonly CrabShellKillRoom m_Room;
        private readonly float m_Distance;

        /// <param name="distance">На каком расстоянии от игрока бот хватает (Distance анимации убийства).</param>
        public CrabShellAttackState(CrabShellKillRoom room, float distance)
        {
            m_Room = room;
            m_Distance = distance;
        }

        public override void Enter(NpcBlackboard blackboard)
        {
            base.Enter(blackboard);

            if (blackboard.Definition.AttackKind == NpcAttackKind.Kill && !blackboard.Controller.IsPlayerCaptured)
            {
                m_Room.TurnToFreeSpace(blackboard, m_Distance);
            }
        }
    }
}
