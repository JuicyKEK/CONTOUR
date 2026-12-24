using UnityEngine;

namespace Game.Scripts.NPC.Runtime.Interfaces
{
    /// <summary>
    /// Слух бота. Состояния, в которых бот прислушивается, спрашивают его каждый кадр.
    /// </summary>
    public interface INpcHearing
    {
        /// <summary>Бот только что услышал игрока: place - где. На один звук отвечает один раз.</summary>
        bool TryHear(out Vector3 place);
    }
}
