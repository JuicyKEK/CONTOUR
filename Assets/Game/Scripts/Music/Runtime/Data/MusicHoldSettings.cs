using System;
using UnityEngine;

namespace Game.Scripts.Music.Data
{
    /// <summary>
    /// Выдержка: сколько секунд уровень ещё держится, когда причины для него уже нет.
    /// </summary>
    [Serializable]
    public struct MusicHoldSettings
    {
        [Tooltip("Уровень 1: врагов рядом уже нет.")]
        [Min(0f)] public float Near;
        [Tooltip("Уровень 2: игрока уже не ищут.")]
        [Min(0f)] public float Search;
        [Tooltip("Уровень 3: погоня кончилась.")]
        [Min(0f)] public float Chase;

        public MusicHoldSettings(float near, float search, float chase)
        {
            Near = near;
            Search = search;
            Chase = chase;
        }

        public float GetSeconds(MusicLevel level)
        {
            switch (level)
            {
                case MusicLevel.Near:
                    return Near;

                case MusicLevel.Search:
                    return Search;

                case MusicLevel.Chase:
                    return Chase;

                default:
                    return 0f;
            }
        }
    }
}
