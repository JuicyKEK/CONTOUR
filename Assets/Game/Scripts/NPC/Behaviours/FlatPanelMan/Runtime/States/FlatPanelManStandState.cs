using System;
using Game.Scripts.NPC.Behaviours.Common;
using Game.Scripts.NPC.Runtime.Core;
using Game.Scripts.NPC.Runtime.States;

namespace Game.Scripts.NPC.Behaviours.FlatPanelMan
{
    /// <summary>
    /// Стоит на своём месте плитой (подменяет Idle), под взглядом неподвижен. Игрок рядом и давно на него не смотрит - идёт к нему.
    /// </summary>
    public class FlatPanelManStandState : NpcIdleState
    {
        private readonly FlatPanelManSight m_Sight;
        private readonly FlatPanelManSettingsSO m_Settings;
        private readonly NpcHome m_Home;
        private readonly FlatPanelManPose m_Pose;
        private readonly Func<bool> m_IsPlayerInYard;
        private readonly Func<bool> m_IsHeld;

        public FlatPanelManStandState(FlatPanelManSight sight, FlatPanelManSettingsSO settings, NpcHome home, FlatPanelManPose pose,
            Func<bool> isPlayerInYard, Func<bool> isHeld)
        {
            m_Sight = sight;
            m_Settings = settings;
            m_Home = home;
            m_Pose = pose;
            m_IsPlayerInYard = isPlayerInYard;
            m_IsHeld = isHeld;
        }

        // Не штатный вход в Idle: тот ставит обычную стойку.
        public override void Enter(NpcBlackboard blackboard)
        {
            NpcNavigation.Halt(blackboard.Agent);
            m_Pose.Settle();
        }

        public override NpcStateId? Tick(NpcBlackboard blackboard, float deltaTime)
        {
            bool isHeld = m_IsHeld();
            m_Pose.SetFrozen(isHeld || m_Sight.UnseenSeconds < m_Settings.ResumeSeconds);

            if (isHeld || m_Sight.UnseenSeconds < m_Settings.LeaveSeconds)
            {
                return null;
            }

            bool isPlayerNear = blackboard.DistanceToPlayer <= m_Settings.NoticeDistance && m_IsPlayerInYard();
            return m_Home.IsAway || isPlayerNear ? NpcStateId.Approach : null;
        }

        public override void Exit(NpcBlackboard blackboard)
        {
            m_Pose.SetFrozen(false);
            base.Exit(blackboard);
        }
    }
}
