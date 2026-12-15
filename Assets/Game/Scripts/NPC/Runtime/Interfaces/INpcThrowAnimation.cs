using Game.Scripts.NPC.Runtime.Data;

namespace Game.Scripts.NPC.Runtime.Interfaces
{
    /// <summary>Профиль анимаций бота, который хватает и бросает игрока (NpcController.GrabAndThrowPlayer).</summary>
    public interface INpcThrowAnimation
    {
        NpcThrowClip Throw { get; }
    }
}
