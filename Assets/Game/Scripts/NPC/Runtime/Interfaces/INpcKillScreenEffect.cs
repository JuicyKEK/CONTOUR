using Game.Scripts.NPC.Runtime.Data;

namespace Game.Scripts.NPC.Runtime.Interfaces
{
    /// <summary>Профиль анимаций бота, у которого по ходу одной из анимаций убийства меняется экран игрока (EyeStabScreenView).</summary>
    public interface INpcKillScreenEffect
    {
        NpcKillScreenEffect KillScreenEffect { get; }
    }
}
