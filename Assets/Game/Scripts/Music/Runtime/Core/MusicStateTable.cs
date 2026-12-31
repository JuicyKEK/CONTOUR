using System.Collections.Generic;
using Game.Scripts.Music.Data;
using Game.Scripts.NPC.Runtime.Core;

namespace Game.Scripts.Music.Core
{
    /// <summary>
    /// Быстрый поиск уровня по состоянию монстра. Состояние, которого нет в списке, - обычный враг рядом (уровень 1).
    /// </summary>
    public sealed class MusicStateTable
    {
        private readonly Dictionary<int, MusicStateLevel> m_Levels = new();

        public MusicStateTable(IReadOnlyList<MusicStateLevel> levels)
        {
            for (int i = 0; i < levels.Count; i++)
            {
                m_Levels[(int)levels[i].State] = levels[i];
            }
        }

        public MusicStateLevel Get(NpcStateId state)
        {
            return m_Levels.TryGetValue((int)state, out var level) ? level : new MusicStateLevel(state, MusicLevel.Near);
        }
    }
}
