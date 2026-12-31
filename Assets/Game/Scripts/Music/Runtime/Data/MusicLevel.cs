using UnityEngine;

namespace Game.Scripts.Music.Data
{
    /// <summary>
    /// Уровень музыки. Номер важен: слой каждого следующего уровня ложится поверх слоёв предыдущих.
    /// </summary>
    public enum MusicLevel
    {
        [InspectorName("0 - Спокойно")]
        Calm = 0,

        [InspectorName("1 - Враги рядом")]
        Near = 1,

        [InspectorName("2 - Враг ищет игрока")]
        Search = 2,

        [InspectorName("3 - Погоня")]
        Chase = 3
    }
}
