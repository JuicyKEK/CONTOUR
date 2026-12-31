using System;
using UnityEngine;

namespace Game.Scripts.Music.Data
{
    /// <summary>
    /// На каком расстоянии монстр влияет на музыку. Высота считается отдельно: монстр этажом ниже стоит в четырёх метрах, но
    /// рядом его нет.
    /// </summary>
    [Serializable]
    public struct MusicThreatDistances
    {
        [Tooltip("Уровень 1: монстр рядом, если он не дальше этого по полу, м.")]
        [Min(0f)] public float Near;
        [Tooltip("Уровень 1: и не выше и не ниже игрока, чем на столько, м (этаж жилого комплекса - 3.96).")]
        [Min(0f)] public float NearHeight;
        [Tooltip("Уровни 2 и 3: монстр, который гонится или ищет дальше этого по полу, м, музыку уже не держит.")]
        [Min(0f)] public float Hunt;
        [Tooltip("Уровни 2 и 3: то же по высоте, м. Нужно для монстра, запертого этажом ниже: он «гонится» вечно.")]
        [Min(0f)] public float HuntHeight;
        [Tooltip("Уровень 3: сколько секунд подряд погоня должна быть дальше Hunt или Hunt Height, чтобы перестать считаться. " +
                 "На лестнице между игроком и монстром этаж бывает и в настоящей погоне.")]
        [Min(0f)] public float AwaySeconds;
    }
}
