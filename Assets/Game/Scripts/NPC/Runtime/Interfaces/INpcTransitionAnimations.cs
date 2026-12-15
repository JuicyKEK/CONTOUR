using System.Collections.Generic;
using Game.Scripts.NPC.Runtime.Data;

namespace Game.Scripts.NPC.Runtime.Interfaces
{
    /// <summary>Профиль анимаций бота с промежуточными анимациями: встаёт из-за стола, садится (NpcAnimatorDriver).</summary>
    public interface INpcTransitionAnimations
    {
        IReadOnlyList<NpcTransitionClip> TransitionClips { get; }
    }
}
