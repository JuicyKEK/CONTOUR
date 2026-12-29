using Game.Scripts.NPC.Runtime.Core;

namespace Game.Scripts.NPC.Behaviours.FlatPanelMan
{
    /// <summary>
    /// FlatPanelMan не бегает (подменяет Chase): штатный захват сорвался или погоню велел сюжет - он снова подходит.
    /// </summary>
    public class FlatPanelManChaseState : NpcState
    {
        public override NpcStateId Id => NpcStateId.Chase;

        public override NpcStateId? Tick(NpcBlackboard blackboard, float deltaTime)
        {
            return NpcStateId.Approach;
        }
    }
}
