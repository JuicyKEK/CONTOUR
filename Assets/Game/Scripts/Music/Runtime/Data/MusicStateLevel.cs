using System;
using Game.Scripts.NPC.Runtime.Core;
using UnityEngine;

namespace Game.Scripts.Music.Data
{
    /// <summary>
    /// Какой уровень музыки даёт состояние монстра.
    /// </summary>
    [Serializable]
    public struct MusicStateLevel
    {
        public NpcStateId State;
        [Tooltip("Уровень, пока монстр в этом состоянии. Уровень 1 даёт только монстр рядом.")]
        public MusicLevel Level;
        [Tooltip("Если до этого состояния уровень был выше, он остаётся - но не выше этого. Например, монстр бежит к месту, где " +
                 "потерял игрока: после погони это ещё погоня (3), а на шум - только поиск (2).")]
        public MusicLevel KeepsUpTo;

        public MusicStateLevel(NpcStateId state, MusicLevel level, MusicLevel keepsUpTo)
        {
            State = state;
            Level = level;
            KeepsUpTo = keepsUpTo;
        }

        public MusicStateLevel(NpcStateId state, MusicLevel level) : this(state, level, level)
        {
        }
    }
}
