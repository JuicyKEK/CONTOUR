using System;
using Game.Scripts.Music.Data;

namespace Game.Scripts.Music.Core
{
    /// <summary>
    /// Когда и какой призвук прозвучит. Момент случайный, у каждого уровня своя частота; звучат списки всех открытых уровней.
    /// Призвуки не накладываются никогда, даже с разных уровней: пока звучит один, остальные ждут его конца и выбирают момент
    /// заново. Один и тот же подряд не повторяется, если в списке есть другие.
    /// </summary>
    public sealed class MusicAccentSchedule
    {
        private struct Track
        {
            public int Count;
            public float Frequency;
            public int LastIndex;
            public bool IsOpen;
            public double NextTime;
        }

        private readonly Random m_Random;
        private readonly Track[] m_Tracks = new Track[(int)MusicLevel.Chase + 1];
        private double m_BusyUntil = double.NegativeInfinity;
        private int m_TakenTrack;

        public MusicAccentSchedule(Random random)
        {
            m_Random = random;
        }

        public void Reset()
        {
            Array.Clear(m_Tracks, 0, m_Tracks.Length);
            m_BusyUntil = double.NegativeInfinity;
        }

        /// <summary>Список уровня сменился (0 призвуков - ничего не звучит).</summary>
        public void SetList(MusicLevel level, int count, float frequency)
        {
            m_Tracks[(int)level] = new Track { Count = count, Frequency = frequency, LastIndex = -1 };
        }

        /// <summary>Когда следующий призвук уровня; бесконечность - не назначен.</summary>
        public double GetNextTime(MusicLevel level)
        {
            var track = m_Tracks[(int)level];
            return track.IsOpen ? track.NextTime : double.PositiveInfinity;
        }

        /// <summary>
        /// Пора ли прозвучать призвуку. True - его надо включить сейчас и сообщить длину (<see cref="Begin"/>).
        /// </summary>
        public bool TryTake(double time, MusicLevel openLevel, out MusicLevel level, out int index)
        {
            int best = -1;

            for (int i = 0; i < m_Tracks.Length; i++)
            {
                ref var track = ref m_Tracks[i];
                bool isOpen = i <= (int)openLevel && track.Count > 0;

                if (isOpen && !track.IsOpen)
                {
                    track.NextTime = Math.Max(time, m_BusyUntil) + GetGap(track.Frequency);
                }

                track.IsOpen = isOpen;

                if (isOpen && track.NextTime <= time && (best < 0 || track.NextTime < m_Tracks[best].NextTime))
                {
                    best = i;
                }
            }

            level = (MusicLevel)Math.Max(0, best);
            index = -1;

            if (best < 0 || time < m_BusyUntil)
            {
                return false;
            }

            index = PickIndex(ref m_Tracks[best]);
            m_TakenTrack = best;
            return true;
        }

        /// <summary>Взятый призвук зазвучал и кончится через seconds.</summary>
        public void Begin(double time, double seconds)
        {
            m_BusyUntil = time + Math.Max(0d, seconds);

            for (int i = 0; i < m_Tracks.Length; i++)
            {
                ref var track = ref m_Tracks[i];

                if (i == m_TakenTrack || track.NextTime < m_BusyUntil + MusicAccentRange.Pause)
                {
                    track.NextTime = m_BusyUntil + GetGap(track.Frequency);
                }
            }
        }

        private double GetGap(float frequency)
        {
            return MusicAccentRange.Pause + m_Random.NextDouble() * MusicAccentRange.GetWidth(frequency);
        }

        private int PickIndex(ref Track track)
        {
            int index;

            if (track.LastIndex < 0 || track.Count == 1)
            {
                index = m_Random.Next(track.Count);
            }
            else
            {
                // Любой, кроме прошлого.
                index = (track.LastIndex + 1 + m_Random.Next(track.Count - 1)) % track.Count;
            }

            track.LastIndex = index;
            return index;
        }
    }
}
