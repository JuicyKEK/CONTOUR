using Game.Scripts.NPC.Runtime.Core;
using Game.Scripts.NPC.Runtime.States;

namespace Game.Scripts.NPC.Behaviours.PoolManager
{
    /// <summary>
    /// Погоня PoolManager на суше - штатная (скорость погони типа бота, догнал - убийство Kill_PoolManager). Зрение почти слепое:
    /// присевшего и игрока в шкафу не видит (PoolManagerSenses.Begin). Потерял - идёт на последний звук и шарит рукой
    /// (GoToLastSeen), а не в штатный поиск. Заперт в сауне или не на суше - в спокойное состояние.
    /// </summary>
    public sealed class PoolManagerChaseState : NpcChaseState
    {
        private readonly PoolManagerMind m_Mind;

        public PoolManagerChaseState(PoolManagerMind mind)
        {
            m_Mind = mind;
        }

        public override NpcStateId? Tick(NpcBlackboard blackboard, float deltaTime)
        {
            if (m_Mind.Phase != PoolManagerPhase.Land || m_Mind.IsTrapped)
            {
                return NpcStateId.Patrol;
            }

            m_Mind.Senses.Begin(blackboard);
            var next = base.Tick(blackboard, deltaTime);
            m_Mind.Senses.End(blackboard);
            return next == NpcStateId.Search ? NpcStateId.GoToLastSeen : next;
        }
    }
}
