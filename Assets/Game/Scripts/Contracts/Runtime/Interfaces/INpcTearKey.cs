using UnityEngine;

namespace Game.Scripts.Contracts
{
    /// <summary>
    /// Ключ разрыва (Key_Utility у NpcTearApartBehaviour) - только для чтения: виды в префабе модели (кровь разрыва) не могут
    /// сослаться на объект сцены и берут его отсюда через GetComponentInParent.
    /// </summary>
    public interface INpcTearKey
    {
        /// <summary>Ключ разрыва; нет (уже в инвентаре, уничтожен) - null.</summary>
        GameObject TearKey { get; }
    }
}
