using Game.Scripts.Music.Core;
using Game.Scripts.Music.Data;
using Game.Scripts.Music.Interfaces;
using UnityEngine;

namespace Game.Scripts.Music.View
{
    /// <summary>
    /// Играет один набор: все слои запускаются в один момент часов звука и играют не останавливаясь, переходы между уровнями -
    /// только громкость (<see cref="MusicLayerPlanner"/>). Дек два: при смене локации один набор уходит, другой входит.
    /// </summary>
    public sealed class MusicDeck : IMusicRiser
    {
        // Через сколько секунд после команды начинается мелодия: все источники должны успеть встать в очередь.
        private const double StartLead = 0.25;

        // Закрытый слой не совсем на нуле: беззвучный источник Unity может остановить, и он разошёлся бы с остальными.
        private const float ClosedVolume = 0.0001f;

        private const float RiserCancelSeconds = 0.4f;

        private readonly MusicClipBank m_Bank;
        private readonly MusicLayerPlanner m_Planner;
        private readonly AudioSource[] m_Layers = new AudioSource[MusicSetSO.LevelCount];

        // Аплифтеров два: новый может начаться, пока отменённый ещё стихает.
        private readonly AudioSource[] m_Risers = new AudioSource[2];
        private readonly MusicRamp[] m_RiserGains = new MusicRamp[2];
        private readonly float[] m_RiserVolumes = new float[2];
        private int m_Riser;
        private MusicBarGrid? m_AlignTo;
        private double m_Time;
        private float m_Gain;
        private bool m_IsActive;
        private bool m_IsStarted;

        public MusicSetSO Set { get; private set; }
        public MusicLayerPlanner Planner => m_Planner;
        public bool IsStarted => m_IsStarted;

        /// <summary>Играет или входит; false - уходит или пуста.</summary>
        public bool IsActive => m_IsActive;

        /// <summary>Громкость набора: растёт, когда локация началась, и падает, когда кончилась.</summary>
        public float Gain => m_Gain;

        public MusicDeck(MusicSourceFactory sources, MusicClipBank bank)
        {
            m_Bank = bank;
            m_Planner = new MusicLayerPlanner(this);

            for (int i = 0; i < m_Layers.Length; i++)
            {
                m_Layers[i] = sources.Create(true);
            }

            for (int i = 0; i < m_Risers.Length; i++)
            {
                m_Risers[i] = sources.Create(false);
            }
        }

        /// <summary>Играть этот набор с начала: мелодия плавно входит, когда загрузятся её звуки.</summary>
        /// <param name="alignTo">Такты уходящей мелодии: новая начнётся с границы такта, и доли двух мелодий совпадут, если темп
        /// у них один. Null - начать сразу.</param>
        public void Play(MusicSetSO set, MusicBarGrid? alignTo)
        {
            Stop();
            Set = set;
            m_AlignTo = alignTo;
            m_Bank.AcquireMusic(set);
            m_IsActive = true;
        }

        /// <summary>Та же мелодия, но с настройками другого набора.</summary>
        public void Continue(MusicSetSO set)
        {
            m_Bank.AcquireMusic(set);
            m_Bank.ReleaseMusic(Set);
            Set = set;
            m_IsActive = true;
        }

        /// <summary>Мелодия плавно уходит, потом останавливается.</summary>
        public void FadeOut()
        {
            m_IsActive = false;
            m_Planner.Stop();
        }

        public void Stop()
        {
            foreach (var layer in m_Layers)
            {
                Clear(layer);
            }

            foreach (var riser in m_Risers)
            {
                Clear(riser);
            }

            if (Set != null)
            {
                m_Bank.ReleaseMusic(Set);
                Set = null;
            }

            m_IsStarted = false;
            m_IsActive = false;
            m_Gain = 0f;
        }

        /// <summary>Часы звука начались заново (сменилось устройство вывода): мелодия - тоже.</summary>
        public void Restart()
        {
            m_IsStarted = false;
            m_AlignTo = null;
        }

        public void Tick(double time, float deltaTime, MusicLevel level, float volume, float fadeSeconds)
        {
            if (Set == null)
            {
                return;
            }

            m_Time = time;

            if (!m_IsStarted && m_IsActive)
            {
                if (MusicClipBank.IsMusicLoading(Set))
                {
                    return;
                }

                StartMusic(level);
            }

            m_Gain = Mathf.MoveTowards(m_Gain, m_IsActive ? 1f : 0f, deltaTime / Mathf.Max(0.01f, fadeSeconds));

            if (!m_IsActive && (m_Gain <= 0f || !m_IsStarted))
            {
                Stop();
                return;
            }

            if (m_IsActive)
            {
                m_Planner.Tick(time, level);
            }

            ApplyVolume(volume * Smooth(m_Gain));
        }

        int IMusicRiser.GetBars(MusicLevel level)
        {
            return Set.GetLayer(level).Riser != null ? Set.RiserBars : 0;
        }

        double IMusicRiser.GetSeconds(MusicLevel level)
        {
            return MusicSetSO.GetSeconds(Set.GetLayer(level).Riser);
        }

        void IMusicRiser.Schedule(MusicLevel level, double startTime)
        {
            m_Riser = (m_Riser + 1) % m_Risers.Length;
            m_RiserGains[m_Riser] = MusicRamp.Constant(1f);
            m_RiserVolumes[m_Riser] = Set.GetLayer(level).RiserVolume;
            var source = m_Risers[m_Riser];
            source.Stop();
            source.clip = Set.GetLayer(level).Riser;
            source.volume = 0f;
            source.PlayScheduled(startTime);
        }

        void IMusicRiser.Cancel()
        {
            m_RiserGains[m_Riser] = new MusicRamp(1f, 0f, m_Time, m_Time + RiserCancelSeconds);
        }

#if UNITY_EDITOR
        /// <summary>На сколько секунд сама мелодия разошлась с тактами, по которым считаются переходы.</summary>
        public double GetDrift()
        {
            foreach (var layer in m_Layers)
            {
                if (layer.clip != null && layer.isPlaying && m_Time > m_Planner.Grid.StartTime)
                {
                    double length = MusicSetSO.GetSeconds(layer.clip);
                    double drift = ((double)layer.timeSamples / layer.clip.frequency - (AudioSettings.dspTime - m_Planner.Grid.StartTime)) % length;
                    return drift > length * 0.5 ? drift - length : drift < -length * 0.5 ? drift + length : drift;
                }
            }

            return 0d;
        }
#endif

        private void StartMusic(MusicLevel level)
        {
            double startTime = m_AlignTo?.GetBoundary(m_Time + StartLead) ?? m_Time + StartLead;

            for (int i = 0; i < m_Layers.Length; i++)
            {
                m_Layers[i].Stop();
                m_Layers[i].clip = Set.GetLayer((MusicLevel)i).Clip;
                m_Layers[i].volume = ClosedVolume;

                if (m_Layers[i].clip != null)
                {
                    m_Layers[i].PlayScheduled(startTime);
                }
            }

            foreach (var riser in m_Risers)
            {
                riser.Stop();
            }

            m_Planner.Start(new MusicBarGrid(startTime, Set.GetBarSeconds()), level, Set.FadeOutBars);
            m_IsStarted = true;
        }

        private void ApplyVolume(float volume)
        {
            for (int i = 0; i < m_Layers.Length; i++)
            {
                var level = (MusicLevel)i;
                float gain = Smooth(m_Planner.GetGain(level, m_Time));
                m_Layers[i].volume = Mathf.Max(ClosedVolume, gain * Set.GetLayer(level).Volume * volume);
            }

            for (int i = 0; i < m_Risers.Length; i++)
            {
                float gain = m_RiserGains[i].GetValue(m_Time);
                m_Risers[i].volume = gain * m_RiserVolumes[i] * volume;

                if (gain <= 0f && m_Risers[i].isPlaying)
                {
                    m_Risers[i].Stop();
                }
            }
        }

        // Ровное затухание громкости слышно как обрыв в конце, квадратичное - как плавное.
        private static float Smooth(float gain)
        {
            return gain * gain;
        }

        private static void Clear(AudioSource source)
        {
            if (source != null)
            {
                source.Stop();
                source.clip = null;
            }
        }
    }
}
