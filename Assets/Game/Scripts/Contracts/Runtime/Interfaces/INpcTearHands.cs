using UnityEngine;

namespace Game.Scripts.Contracts
{
    /// <summary>
    /// Модель рук игрока разрыва (у PlayerHandsTearView) - только для чтения: виды в префабе модели (кровь на перчатке)
    /// не могут сослаться на объект сцены и берут её отсюда через GetComponentInParent.
    /// </summary>
    public interface INpcTearHands
    {
        /// <summary>Модель рук разрыва (включена только пока рвут).</summary>
        GameObject TearHands { get; }
    }
}
