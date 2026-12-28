using System.Collections.Generic;

namespace Game.Scripts.NPC.Runtime.Interfaces
{
    /// <summary>
    /// Профиль анимаций бота, у которого шаг и бег начинаются, пока он ещё стоит: ноги не скользят (NpcAnimatorDriver).
    /// </summary>
    public interface INpcWalkAnimations
    {
        /// <summary>Состояния аниматора, в которых бот идёт или бежит.</summary>
        IReadOnlyList<string> WalkStates { get; }
    }
}
