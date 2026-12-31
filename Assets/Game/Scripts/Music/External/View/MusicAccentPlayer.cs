using System.Collections.Generic;
using Game.Scripts.Music.Core;
using Game.Scripts.Music.Data;
using UnityEngine;

namespace Game.Scripts.Music.View
{
    /// <summary>
    /// Призвуки набора. Источник один на все уровни и локации, поэтому два призвука разом не прозвучат никогда. Когда и какой -
    /// решает <see cref="MusicAccentSchedule"/>.
    /// </summary>
    public sealed class MusicAccentPlayer
    {
        private readonly AudioSource m_Source;
        private readonly MusicClipBank m_Bank;
        private readonly MusicAccentSchedule m_Schedule = new(new System.Random());
        private readonly List<AudioClip>[] m_Clips = new List<AudioClip>[MusicSetSO.LevelCount];
        private MusicSetSO m_Set;
        private AudioClip m_Playing;
        private double m_EndTime;
        private float m_Volume;

        public MusicAccentSchedule Schedule => m_Schedule;

        /// <summary>Что звучит сейчас (null - ничего).</summary>
        public AudioClip Playing => m_Playing;

        public MusicAccentPlayer(MusicSourceFactory sources, MusicClipBank bank)
        {
            m_Source = sources.Create(false);
            m_Bank = bank;

            for (int i = 0; i < m_Clips.Length; i++)
            {
                m_Clips[i] = new List<AudioClip>();
            }
        }

        /// <summary>Набор сменился. Призвук прежнего набора, если он звучит, доигрывает.</summary>
        public void SetMusic(MusicSetSO set)
        {
            if (m_Set == set)
            {
                return;
            }

            m_Set = set;

            for (int i = 0; i < m_Clips.Length; i++)
            {
                foreach (var clip in m_Clips[i])
                {
                    m_Bank.Release(clip);
                }

                m_Clips[i].Clear();
                var level = (MusicLevel)i;
                var layer = set != null ? set.GetLayer(level) : null;

                if (layer != null)
                {
                    foreach (var clip in layer.Accents)
                    {
                        if (clip != null)
                        {
                            m_Bank.Acquire(clip);
                            m_Clips[i].Add(clip);
                        }
                    }
                }

                m_Schedule.SetList(level, m_Clips[i].Count, layer?.AccentFrequency ?? 0f);
            }
        }

        /// <summary>Часы звука начались заново: назначенные моменты больше ничего не значат.</summary>
        public void Restart()
        {
            var set = m_Set;
            Finish();
            m_Schedule.Reset();
            SetMusic(null);
            SetMusic(set);
        }

        public void Tick(double time, MusicLevel openLevel, bool canStart, float volume)
        {
            if (m_Playing != null)
            {
                m_Source.volume = m_Volume * volume;

                if (time >= m_EndTime)
                {
                    Finish();
                }
            }

            if (canStart && m_Schedule.TryTake(time, openLevel, out var level, out int index))
            {
                Play(time, m_Clips[(int)level][index], m_Set.GetLayer(level).AccentVolume, volume);
            }
        }

        private void Play(double time, AudioClip clip, float clipVolume, float volume)
        {
            m_Schedule.Begin(time, MusicSetSO.GetSeconds(clip));

            if (clip.loadState != AudioDataLoadState.Loaded)
            {
                return;
            }

            m_Bank.Acquire(clip);
            m_Playing = clip;
            m_EndTime = time + MusicSetSO.GetSeconds(clip);
            m_Volume = clipVolume;
            m_Source.clip = clip;
            m_Source.volume = clipVolume * volume;
            m_Source.Play();
        }

        private void Finish()
        {
            if (m_Playing == null)
            {
                return;
            }

            m_Source.Stop();
            m_Source.clip = null;
            m_Bank.Release(m_Playing);
            m_Playing = null;
        }
    }
}
