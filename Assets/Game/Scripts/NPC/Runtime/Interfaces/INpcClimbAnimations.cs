using Game.Scripts.NPC.Runtime.Data;

namespace Game.Scripts.NPC.Runtime.Interfaces
{
    /// <summary>Профиль анимаций бота, который перелезает по связям NavMesh (NpcClimbLink, NpcClimbLinkTraversal).</summary>
    public interface INpcClimbAnimations
    {
        bool HasClimbClips { get; }

        /// <summary>Анимация перелезания с этим состоянием аниматора. False - такой нет.</summary>
        bool TryGetClimbClip(string animatorState, out NpcClimbClip clip);
    }
}
