using Game.Scripts.NPC.Runtime.Core;

namespace Game.Scripts.NPC.Behaviours.Fearful
{
    /// <summary>
    /// Выглядывает из-за угла (CurrentCorner): встаёт в позу угла и смотрит на зал головами.
    ///  - игрок заметил его или после первой погони подошёл вплотную - бежит (Panic);
    ///  - игрок не преследует его Relocate Seconds - крадётся к ближайшему к игроку углу, откуда игрока видно (Sneak);
    ///  - он не у этого угла (поставили в другом месте) - сначала идёт к углу (Sneak).
    /// </summary>
    public class FearfulPeekState : NpcState
    {
        // Дальше этого от позы угла, м, - он не у угла.
        private const float AtCornerDistance = 1.5f;

        private readonly FearfulContext m_Context;
        private bool m_IsPosed;

        public FearfulPeekState(FearfulContext context)
        {
            m_Context = context;
        }

        public override NpcStateId Id => NpcStateId.Peek;

        public override void Enter(NpcBlackboard blackboard)
        {
            m_IsPosed = false;
            NpcNavigation.Halt(blackboard.Agent);
            blackboard.Controller.PlayAnimationSound(m_Context.Settings.PeekKey);
        }

        public override NpcStateId? Tick(NpcBlackboard blackboard, float deltaTime)
        {
            if (m_Context.IsTorn)
            {
                return null;
            }

            var corner = m_Context.CurrentCorner;

            // Поза - не в Enter: смена состояния снимает позу (NpcController.OnStateChanged) уже после Enter.
            if (!m_IsPosed)
            {
                m_IsPosed = true;

                if (corner != null && !FearfulContext.IsNear(blackboard.Self, corner, AtCornerDistance))
                {
                    m_Context.TargetCorner = corner;
                    return NpcStateId.Sneak;
                }

                if (corner != null && corner.Pose != null)
                {
                    blackboard.Controller.SetPose(corner.Pose);
                }
            }

            if (m_Context.IsScared)
            {
                return NpcStateId.Panic;
            }

            return m_Context.TryPickRelocation(blackboard) ? NpcStateId.Sneak : null;
        }
    }
}
