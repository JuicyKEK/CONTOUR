using Game.Scripts.NPC.Behaviours.Common;
using Game.Scripts.NPC.Runtime.Core;
using Game.Scripts.NPC.Runtime.States;

namespace Game.Scripts.NPC.Behaviours.Mimic
{
    /// <summary>
    /// Стоящий мимик возвращается на своё место (подменяет MoveTo): после погони и после знака ошибки, в котором повернулся за
    /// игроком. Бег игрока злит его и по пути.
    /// </summary>
    public class MimicReturnState : NpcMoveToState
    {
        private readonly MimicAnger m_Anger;
        private readonly NpcHome m_Home;

        public MimicReturnState(MimicAnger anger, NpcHome home)
        {
            m_Anger = anger;
            m_Home = home;
        }

        public override NpcStateId? Tick(NpcBlackboard blackboard, float deltaTime)
        {
            // Идёт по команде сюжета, а не на место.
            if (!m_Home.IsAway)
            {
                return base.Tick(blackboard, deltaTime);
            }

            if (m_Anger.IsWarning)
            {
                return NpcStateId.Notice;
            }

            var next = base.Tick(blackboard, deltaTime);

            if (next != NpcStateId.Idle)
            {
                return next;
            }

            m_Home.Arrive();
            return blackboard.CalmState;
        }

        protected override string GetStartSoundKey(NpcBlackboard blackboard)
        {
            return m_Home.IsAway ? null : base.GetStartSoundKey(blackboard);
        }
    }
}
