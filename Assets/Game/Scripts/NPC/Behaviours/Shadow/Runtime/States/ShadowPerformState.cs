using Game.Scripts.NPC.Runtime.Core;
using Game.Scripts.NPC.Runtime.States;

namespace Game.Scripts.NPC.Behaviours.Shadow
{
    /// <summary>
    /// Действие на месте - штатное. Пока бот осматривается там, где потерял игрока, он видит и слышит.
    /// </summary>
    public class ShadowPerformState : NpcPerformState
    {
        private readonly ShadowSenses m_Senses;
        private readonly string m_LookAroundKey;

        public ShadowPerformState(ShadowSenses senses, string lookAroundKey)
        {
            m_Senses = senses;
            m_LookAroundKey = lookAroundKey;
        }

        public override NpcStateId? Tick(NpcBlackboard blackboard, float deltaTime)
        {
            m_Senses.Begin(blackboard);
            NpcStateId? next = null;

            if (!string.IsNullOrEmpty(m_LookAroundKey) && blackboard.PerformKey == m_LookAroundKey)
            {
                next = m_Senses.React(blackboard);
            }

            next ??= base.Tick(blackboard, deltaTime);
            m_Senses.End(blackboard);
            return next;
        }
    }
}
