using Game.Scripts.NPC.Runtime.Core;
using Game.Scripts.NPC.Runtime.States;

namespace Game.Scripts.NPC.Behaviours.Shadow
{
    /// <summary>
    /// Погоня ElevatorShadow - штатная (скорость погони типа бота, двери открывает, догнал - атака-убийство). Игрок спрятался в
    /// шкаф - не виден. Потерял - идёт туда, где видел последним (GoToLastSeen), а не в штатный поиск.
    /// </summary>
    public class ShadowChaseState : NpcChaseState
    {
        private readonly ShadowSenses m_Senses;

        public ShadowChaseState(ShadowSenses senses)
        {
            m_Senses = senses;
        }

        public override NpcStateId? Tick(NpcBlackboard blackboard, float deltaTime)
        {
            m_Senses.Begin(blackboard);
            var next = base.Tick(blackboard, deltaTime);
            m_Senses.End(blackboard);
            return next == NpcStateId.Search ? NpcStateId.GoToLastSeen : next;
        }
    }
}
