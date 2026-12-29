using Game.Scripts.NPC.Runtime.Core;

namespace Game.Scripts.NPC.Behaviours.CrabShell
{
    /// <summary>
    /// Поиск (штатный переход после погони или команда графа): CrabShell не ищет - сразу идёт ложиться.
    /// </summary>
    public sealed class CrabShellSearchState : NpcState
    {
        public override NpcStateId Id => NpcStateId.Search;

        public override NpcStateId? Tick(NpcBlackboard blackboard, float deltaTime)
        {
            blackboard.Controller.PrepareReturnToCalm();
            return NpcStateId.Patrol;
        }
    }
}
