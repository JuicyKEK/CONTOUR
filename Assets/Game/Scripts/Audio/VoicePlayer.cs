using System;
using DG.Tweening;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Game.Scripts.Audio
{
    /// <summary>
    /// Голос на одном источнике: записи текущего состояния одна за другой с паузами. Состояние сменилось - прежняя запись
    /// быстро затихает, и звучит первая запись нового.
    /// </summary>
    public sealed class VoicePlayer : IDisposable
    {
        private readonly AudioSource m_Source;
        private readonly float m_FadeSeconds;
        private VoiceSet m_Voice;
        private AudioClip m_LastClip;
        private float m_Pause;
        private Tween m_Fade;

        public VoicePlayer(AudioSource source, float fadeSeconds)
        {
            m_Source = source;
            m_FadeSeconds = fadeSeconds;
        }

        public void SetVoice(VoiceSet voice)
        {
            m_Voice = voice;
            m_LastClip = null;
            m_Pause = 0f;

            if (!m_Source.isPlaying || m_Fade != null)
            {
                return;
            }

            m_Fade = m_Source
                .DOFade(0f, m_FadeSeconds)
                .OnComplete(m_Source.Stop)
                .OnKill(() => m_Fade = null);
        }

        public void Tick(float deltaTime)
        {
            // Пауза считается после конца предыдущей записи.
            if (m_Voice == null || m_Fade != null || m_Source.isPlaying)
            {
                return;
            }

            m_Pause -= deltaTime;

            if (m_Pause > 0f)
            {
                return;
            }

            var clip = PickClip(m_Voice.Clips);

            if (clip == null)
            {
                return;
            }

            m_LastClip = clip;
            m_Pause = Random.Range(m_Voice.MinPause, m_Voice.MaxPause);
            m_Source.clip = clip;
            m_Source.volume = m_Voice.Volume;
            m_Source.Play();
        }

        public void Dispose()
        {
            m_Fade?.Kill();
        }

        // Случайная запись, кроме прошлой: порядок считается так, будто её в списке нет.
        private AudioClip PickClip(AudioClip[] clips)
        {
            int last = Array.IndexOf(clips, m_LastClip);
            int count = last >= 0 ? clips.Length - 1 : clips.Length;

            if (count <= 0)
            {
                return null;
            }

            int index = Random.Range(0, count);
            return clips[last >= 0 && index >= last ? index + 1 : index];
        }
    }
}
