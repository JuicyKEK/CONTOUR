using Game.Scripts.NPC.Runtime.Core;
using Game.Scripts.NPC.Runtime.States;

namespace Game.Scripts.NPC.Behaviours.Flesh
{
    /// <summary>
    /// Поиск Flesh_3 вокруг места, где он потерял игрока (подменяет Search) - штатный поиск: места в радиусе Search Radius,
    /// на каждом осматривается, через Local Search Duration снова бродит (числа - в типе бота). Видит игрока в
    /// морозильнике - погоня; игрок за границей - его как будто нет; слух включён и услышал бег - бежит на звук.
    /// </summary>
    public class FleshSearchState : NpcSearchState
    {
        private readonly FleshSenses m_Senses;

        public FleshSearchState(FleshSenses senses)
        {
            m_Senses = senses;
        }

        public override NpcStateId? Tick(NpcBlackboard blackboard, float deltaTime)
        {
            m_Senses.BeginLook(blackboard);
            var next = base.Tick(blackboard, deltaTime);
            m_Senses.EndLook(blackboard);
            return next;
        }

        protected override NpcStateId? ReactToPlayer(NpcBlackboard blackboard)
        {
            return m_Senses.React(blackboard);
        }
    }
}
