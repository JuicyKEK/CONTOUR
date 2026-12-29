using Game.Scripts.NPC.Runtime.Core;
using Game.Scripts.NPC.Runtime.States;

namespace Game.Scripts.NPC.Behaviours.Flesh
{
    /// <summary>
    /// Действие Flesh_3 на месте (подменяет Perform). Пока он осматривается там, где потерял игрока (ключ Look Around Key),
    /// - видит игрока в морозильнике - погоня; услышал бег (слух включён) - бежит на звук. Остальные действия (убийство,
    /// команды графа) - штатные.
    /// </summary>
    public class FleshPerformState : NpcPerformState
    {
        private readonly FleshSenses m_Senses;
        private readonly string m_LookAroundKey;

        public FleshPerformState(FleshSenses senses, string lookAroundKey)
        {
            m_Senses = senses;
            m_LookAroundKey = lookAroundKey;
        }

        public override NpcStateId? Tick(NpcBlackboard blackboard, float deltaTime)
        {
            m_Senses.BeginLook(blackboard);
            var next = TickLooking(blackboard, deltaTime);
            m_Senses.EndLook(blackboard);
            return next;
        }

        private NpcStateId? TickLooking(NpcBlackboard blackboard, float deltaTime)
        {
            if (!string.IsNullOrEmpty(m_LookAroundKey) && blackboard.PerformKey == m_LookAroundKey)
            {
                var reaction = m_Senses.React(blackboard);

                if (reaction.HasValue)
                {
                    return reaction;
                }
            }

            return base.Tick(blackboard, deltaTime);
        }
    }
}
