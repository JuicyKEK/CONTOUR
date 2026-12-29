using Game.Scripts.NPC.Runtime.Core;
using Game.Scripts.NPC.Runtime.States;

namespace Game.Scripts.NPC.Behaviours.CrabShell
{
    /// <summary>
    /// Действие на месте - штатное. Пока осматривается там, где потерял игрока, видит и слышит: увидел - погоня, услышал - туда.
    /// </summary>
    public sealed class CrabShellPerformState : NpcPerformState
    {
        private readonly CrabShellSenses m_Senses;
        private readonly CrabShellSettingsSO m_Settings;

        public CrabShellPerformState(CrabShellSenses senses, CrabShellSettingsSO settings)
        {
            m_Senses = senses;
            m_Settings = settings;
        }

        public override NpcStateId? Tick(NpcBlackboard blackboard, float deltaTime)
        {
            m_Senses.Begin(blackboard);
            NpcStateId? next = null;

            if (!string.IsNullOrEmpty(m_Settings.LookAroundKey) && blackboard.PerformKey == m_Settings.LookAroundKey)
            {
                var player = blackboard.PlayerTransform;

                if (blackboard.CanSeePlayer && player != null && !m_Senses.IsPlayerOut && m_Senses.IsInside(player.position))
                {
                    next = NpcStateId.Chase;
                }
                else if (m_Senses.TryHear(blackboard))
                {
                    next = NpcStateId.GoToLastSeen;
                }
            }

            next ??= base.Tick(blackboard, deltaTime);
            m_Senses.End(blackboard);
            return next;
        }
    }
}
