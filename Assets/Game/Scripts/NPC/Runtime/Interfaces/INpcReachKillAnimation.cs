using Game.Scripts.NPC.Runtime.Data;

namespace Game.Scripts.NPC.Runtime.Interfaces
{
    /// <summary>Профиль анимаций бота, который убивает, не вставая (NpcController.KillInReach).</summary>
    public interface INpcReachKillAnimation
    {
        NpcKillClip ReachKill { get; }
    }
}
