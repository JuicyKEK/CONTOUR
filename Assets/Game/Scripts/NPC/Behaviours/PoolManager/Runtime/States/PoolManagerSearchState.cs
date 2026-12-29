using Game.Scripts.NPC.Runtime.Core;

namespace Game.Scripts.NPC.Behaviours.PoolManager
{
    /// <summary>
    /// Поиск (штатный переход или команда графа): PoolManager не ищет по-штатному - сразу в спокойное состояние (радио, точки
    /// суши; в воде - плавает).
    /// </summary>
    public sealed class PoolManagerSearchState : NpcState
    {
        public override NpcStateId Id => NpcStateId.Search;

        public override NpcStateId? Tick(NpcBlackboard blackboard, float deltaTime)
        {
            blackboard.Controller.PrepareReturnToCalm();
            return NpcStateId.Patrol;
        }
    }
}
