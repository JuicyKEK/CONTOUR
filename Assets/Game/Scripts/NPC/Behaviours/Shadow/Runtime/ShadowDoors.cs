using Game.Scripts.NPC.Runtime.Core;

namespace Game.Scripts.NPC.Behaviours.Shadow
{
    /// <summary>
    /// Закрытая дверь по курсу (как в NpcMoveToState): незапертую ElevatorShadow открывает, если его тип умеет; у запертой
    /// встаёт. Для своих хождений - бродит, идёт к шкафу. true - дальше не пройти.
    /// </summary>
    public static class ShadowDoors
    {
        public static bool HandleAhead(NpcBlackboard blackboard)
        {
            var door = NpcDoorNavigator.DetectDoorAhead(blackboard);

            if (door == null)
            {
                NpcNavigation.SetStopped(blackboard.Agent, false);
                return false;
            }

            if (!door.IsLocked.CurrentValue && blackboard.Definition.CanOpenDoors)
            {
                door.TryOpenBy(blackboard.Controller.GetDoorOpener(false));
                NpcNavigation.SetStopped(blackboard.Agent, false);
                return false;
            }

            NpcNavigation.SetStopped(blackboard.Agent, true);
            return true;
        }
    }
}
