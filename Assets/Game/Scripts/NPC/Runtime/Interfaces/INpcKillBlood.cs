using System.Collections.Generic;
using Game.Scripts.NPC.Runtime.Data;

namespace Game.Scripts.NPC.Runtime.Interfaces
{
    /// <summary>Профиль анимаций, у которого есть кровь и куски в анимациях убийства (раны и окна мешей по секундам анимации).</summary>
    public interface INpcKillBlood
    {
        /// <summary>Все анимации убийства с кровью или кусками.</summary>
        IReadOnlyList<NpcKillBlood> KillBlood { get; }

        /// <summary>Кровь и куски анимации убийства, чьё состояние аниматора - animatorStateHash (shortNameHash).</summary>
        bool TryGetKillBlood(int animatorStateHash, out NpcKillBlood blood);
    }
}
