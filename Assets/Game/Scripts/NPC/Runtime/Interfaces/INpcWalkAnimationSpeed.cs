using System.Collections.Generic;
using Game.Scripts.NPC.Runtime.Data;

namespace Game.Scripts.NPC.Runtime.Interfaces
{
    /// <summary>Профиль анимаций бота, у которого шаг в аниматоре подстраивается под скорость (NpcAnimatorDriver).</summary>
    public interface INpcWalkAnimationSpeed
    {
        /// <summary>Скорости клипов шага по состояниям аниматора. Состояния нет в списке - шаг в нём играет как есть.</summary>
        IReadOnlyList<NpcWalkClipSpeed> WalkClipSpeeds { get; }
    }
}
