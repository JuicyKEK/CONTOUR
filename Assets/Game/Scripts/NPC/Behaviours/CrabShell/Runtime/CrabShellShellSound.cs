using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.CrabShell
{
    /// <summary>
    /// Звуки глыбы кусками (CrabShellSoundPart): свой AudioSource на боте играет кусок клипа и в конце куска стихает. Звуки
    /// ShellHide и StandUp сделаны под целые клипы по 7 с, а глыба играет их кусками и быстрее - целиком они бы не совпали.
    /// </summary>
    public sealed class CrabShellShellSound
    {
        private readonly AudioSource m_Source;
        private readonly float m_Fade;
        private float m_StopAt = -1f;
        private float m_Volume = 1f;

        public CrabShellShellSound(AudioSource source, float fadeSeconds)
        {
            m_Source = source;
            m_Fade = fadeSeconds;

            if (m_Source != null)
            {
                m_Volume = m_Source.volume;
            }
        }

        public void Play(CrabShellSoundPart part)
        {
            if (m_Source == null || part.Clip == null || part.From >= part.Clip.length)
            {
                return;
            }

            m_Source.Stop();
            m_Source.clip = part.Clip;
            m_Source.volume = m_Volume;
            m_Source.time = part.From;
            m_Source.Play();
            float end = part.To > part.From ? Mathf.Min(part.To, part.Clip.length) : part.Clip.length;
            m_StopAt = end;
        }

        /// <summary>Сразу тишина (игрок схвачен, бот выключен).</summary>
        public void Stop()
        {
            if (m_Source != null)
            {
                m_Source.Stop();
                m_Source.volume = m_Volume;
            }

            m_StopAt = -1f;
        }

        public void Tick()
        {
            if (m_Source == null || m_StopAt < 0f)
            {
                return;
            }

            if (!m_Source.isPlaying)
            {
                Stop();
                return;
            }

            float left = m_StopAt - m_Source.time;

            if (left <= 0f)
            {
                Stop();
                return;
            }

            m_Source.volume = m_Fade > 0f ? m_Volume * Mathf.Clamp01(left / m_Fade) : m_Volume;
        }
    }
}
