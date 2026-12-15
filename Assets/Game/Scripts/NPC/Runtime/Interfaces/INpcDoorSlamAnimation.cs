using Game.Scripts.NPC.Runtime.Data;

namespace Game.Scripts.NPC.Runtime.Interfaces
{
    /// <summary>Профиль анимаций бота, который захлопывает дверь рукой (NpcController.SlamDoorShut).</summary>
    public interface INpcDoorSlamAnimation
    {
        NpcDoorSlamClip DoorSlam { get; }
    }
}
