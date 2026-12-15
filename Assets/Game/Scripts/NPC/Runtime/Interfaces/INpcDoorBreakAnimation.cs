using Game.Scripts.NPC.Runtime.Data;

namespace Game.Scripts.NPC.Runtime.Interfaces
{
    /// <summary>Профиль анимаций бота, который выбивает дверь с разбега (NpcController.BreakDoor).</summary>
    public interface INpcDoorBreakAnimation
    {
        NpcDoorBreakClip DoorBreak { get; }
    }
}
