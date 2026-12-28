using System;
using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.HoleFace
{
    /// <summary>
    /// Обход HoleFace рядом с игроком (слова владельца): какую долю времени он неподалёку, как часто проходит там, откуда
    /// видно игрока, и как часто подходит к нему самому.
    /// </summary>
    [Serializable]
    public struct HoleFaceProwlSettings
    {
        [Tooltip("\"Неподалёку от игрока\" - не дальше этого, м по прямой.")]
        [Min(3f)] public float NearDistance;

        [Tooltip("Какую долю времени мини-игры бот держится неподалёку от игрока (0.8 - 80%). Остальное время ходит по " +
                 "дальним точкам маршрута.")]
        [Range(0f, 1f)] public float NearShare;

        [Tooltip("Примерно раз в столько секунд обхода бот проходит в месте, откуда ему видно игрока. Увидел игрока - отсчёт " +
                 "заново.")]
        [Min(1f)] public float SightSeconds;

        [Tooltip("Примерно раз в столько секунд обхода бот подходит к самому игроку. Оказался рядом с ним, осматривал его или " +
                 "гнался за ним - отсчёт заново.")]
        [Min(1f)] public float VisitSeconds;

        [Tooltip("Разброс обоих отсчётов: 0.2 - вместо 15 секунд от 12 до 18.")]
        [Range(0f, 0.9f)] public float Spread;
    }
}
