using Game.Scripts.NPC.Runtime.Core;

namespace Game.Scripts.NPC.Behaviours.Faceless
{
    /// <summary>
    /// Предупреждение (состояние Notice): стоит, трещит шеей, голова поворачивается к игроку (NpcHeadLookView). Игрок отвёл
    /// глаза - взгляд спадает, и монстр возвращается к своему делу. Не отвёл - бросается.
    /// </summary>
    public class FacelessWarningState : NpcState
    {
        private readonly FacelessGaze m_Gaze;
        private readonly FacelessGazeSettingsSO m_Settings;

        public FacelessWarningState(FacelessGaze gaze, FacelessGazeSettingsSO settings)
        {
            m_Gaze = gaze;
            m_Settings = settings;
        }

        public override NpcStateId Id => NpcStateId.Notice;

        public override void Enter(NpcBlackboard blackboard)
        {
            NpcNavigation.Halt(blackboard.Agent);
            blackboard.Controller.PlayAnimationSound(m_Settings.WarningAnimationKey);
            blackboard.Controller.PlayActionSound(m_Settings.WarningSoundKey, m_Settings.WarningSoundStart);
        }

        public override NpcStateId? Tick(NpcBlackboard blackboard, float deltaTime)
        {
            if (m_Gaze.IsFull)
            {
                return NpcStateId.Chase;
            }

            if (!m_Gaze.IsCalm)
            {
                return null;
            }

            blackboard.Controller.PrepareReturnToCalm();
            return blackboard.CalmState;
        }

        public override void Exit(NpcBlackboard blackboard)
        {
            // Запись треска длиннее предупреждения - остаток не доигрывает.
            blackboard.Controller.StopActionLoops();
            NpcNavigation.SetStopped(blackboard.Agent, false);
        }
    }
}
