using System;
using UnityEngine;

namespace Game.Scripts.Music.Data
{
    /// <summary>
    /// Музыка одной локации: четыре уровня, слои которых ложатся друг на друга.
    /// </summary>
    [CreateAssetMenu(menuName = "Game/Music/Music Set", fileName = "MusicSet_")]
    public class MusicSetSO : ScriptableObject
    {
        public const int LevelCount = (int)MusicLevel.Chase + 1;

        // Насколько длина петли может расходиться с темпом: дальше считается, что темп указан не её.
        private const double TempoTolerance = 0.02;

        [Header("Темп - один на все слои и аплифтеры")]
        [Tooltip("Ударов в минуту.")]
        [SerializeField, Range(20f, 300f)] private float m_Bpm = 80f;
        [Tooltip("Ударов в такте (размер 4/4 - 4).")]
        [SerializeField, Range(1, 16)] private int m_BeatsPerBar = 4;

        [Header("Переходы")]
        [Tooltip("Сколько тактов длится аплифтер: начинается на ближайшей границе такта, через столько тактов входит слой.")]
        [SerializeField, Range(1, 8)] private int m_RiserBars = 2;
        [Tooltip("За сколько тактов стихают слои, когда уровень упал.")]
        [SerializeField, Range(0, 8)] private int m_FadeOutBars = 2;

        [Header("Уровни")]
        [Tooltip("0: игроку ничего не угрожает.")]
        [SerializeField] private MusicLayer m_Calm = new();
        [Tooltip("1: рядом враги, которые могут навредить.")]
        [SerializeField] private MusicLayer m_Near = new();
        [Tooltip("2: враг потерял игрока и ищет его.")]
        [SerializeField] private MusicLayer m_Search = new();
        [Tooltip("3: хотя бы один враг гонится за игроком.")]
        [SerializeField] private MusicLayer m_Chase = new();

        public int RiserBars => m_RiserBars;
        public int FadeOutBars => m_FadeOutBars;

        /// <summary>Длина такта по темпу, секунды.</summary>
        public double TempoBarSeconds => 60d / m_Bpm * m_BeatsPerBar;

        public MusicLayer GetLayer(MusicLevel level)
        {
            switch (level)
            {
                case MusicLevel.Near:
                    return m_Near;

                case MusicLevel.Search:
                    return m_Search;

                case MusicLevel.Chase:
                    return m_Chase;

                default:
                    return m_Calm;
            }
        }

        /// <summary>
        /// Длина такта, секунды: точная, из длины самой петли. Округлённый темп (например, 87 вместо 87.02) за полчаса увёл бы такты
        /// от мелодии.
        /// </summary>
        public double GetBarSeconds()
        {
            for (int i = 0; i < LevelCount; i++)
            {
                var clip = GetLayer((MusicLevel)i).Clip;

                if (clip != null && TryGetBars(clip, out int bars))
                {
                    return GetSeconds(clip) / bars;
                }
            }

            return TempoBarSeconds;
        }

        /// <summary>Сколько в звуке тактов этого темпа. False - не целое число.</summary>
        public bool TryGetBars(AudioClip clip, out int bars)
        {
            double exact = GetSeconds(clip) / TempoBarSeconds;
            bars = (int)Math.Round(exact);
            return bars > 0 && Math.Abs(exact - bars) <= TempoTolerance;
        }

        /// <summary>Та же мелодия в том же темпе: при смене локации она просто продолжается.</summary>
        public bool HasSameMusic(MusicSetSO other)
        {
            if (other == null || m_Bpm != other.m_Bpm || m_BeatsPerBar != other.m_BeatsPerBar)
            {
                return false;
            }

            for (int i = 0; i < LevelCount; i++)
            {
                var level = (MusicLevel)i;

                if (GetLayer(level).Clip != other.GetLayer(level).Clip || GetLayer(level).Riser != other.GetLayer(level).Riser)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>AudioClip.length - число с плавающей точкой одинарной точности, по сэмплам точнее.</summary>
        public static double GetSeconds(AudioClip clip)
        {
            return clip != null && clip.frequency > 0 ? (double)clip.samples / clip.frequency : 0d;
        }
    }
}
