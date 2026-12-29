using System;
using Game.Scripts.Basement.Controllers;
using Game.Scripts.Basement.Runtime.Data;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.Basement.View
{
    /// <summary>
    /// Звук струи (<see cref="SteamJetController"/>): гул, пока она бьёт, свист перед ударом, сам удар. Угасая, гул стихает и
    /// садится.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(134)]
    public class SteamJetSoundView : MonoBehaviour, ISequence, IUpdateSequence
    {
        [SerializeField] private SteamJetController m_Jet;

        [Header("Гул")]
        [Tooltip("Источник гула (зациклен).")]
        [SerializeField] private AudioSource m_LoopSource;
        [SerializeField] private AudioClip m_SteamLoop;
        [SerializeField] private AudioClip m_WaterLoop;
        [SerializeField, Range(0f, 1f)] private float m_LoopVolume = 0.8f;
        [Tooltip("За сколько секунд гул набирает силу после удара.")]
        [SerializeField, Min(0.01f)] private float m_LoopRise = 0.25f;

        [Header("Удар")]
        [Tooltip("Источник свиста и удара.")]
        [SerializeField] private AudioSource m_OneShotSource;
        [Tooltip("Свист и дрожь трубы перед ударом.")]
        [SerializeField] private AudioClip m_Warning;
        [Tooltip("Струя ударила.")]
        [SerializeField] private AudioClip m_Burst;

        private IDisposable m_Subscription;
        private float m_Volume;
        private float m_BasePitch = 1f;
        private SteamJetPhase m_LastPhase;

        public void MethodInit()
        {
        }

        public void MethodStart()
        {
            if (m_Jet == null || m_LoopSource == null)
            {
                return;
            }

            m_LoopSource.clip = m_Jet.Kind == SteamJetKind.Steam ? m_SteamLoop : m_WaterLoop;
            m_LoopSource.loop = true;
            // Соседние струи не должны звучать в один голос.
            m_BasePitch = 0.94f + 0.12f * Mathf.Repeat(transform.position.x * 0.37f + transform.position.z * 0.23f, 1f);
            m_LastPhase = m_Jet.Phase.CurrentValue;
            m_Volume = m_LastPhase == SteamJetPhase.On ? 1f : 0f;
            m_Subscription = m_Jet.Phase.Subscribe(OnPhaseChanged);
        }

        public void CustomUpdate()
        {
            if (m_Jet == null || m_LoopSource == null)
            {
                return;
            }

            switch (m_Jet.Phase.CurrentValue)
            {
                case SteamJetPhase.On:
                    m_Volume = Mathf.MoveTowards(m_Volume, 1f, Time.deltaTime / m_LoopRise);
                    m_LoopSource.pitch = m_BasePitch;
                    break;
                case SteamJetPhase.Fading:
                    m_Volume = Mathf.Min(m_Volume, 1f - m_Jet.PhaseProgress);
                    m_LoopSource.pitch = m_BasePitch * Mathf.Lerp(1f, 0.6f, m_Jet.PhaseProgress);
                    break;
                default:
                    m_Volume = 0f;
                    break;
            }

            m_LoopSource.volume = m_Volume * m_LoopVolume;

            if (m_Volume > 0f && !m_LoopSource.isPlaying)
            {
                m_LoopSource.time = m_LoopSource.clip != null ? UnityEngine.Random.Range(0f, m_LoopSource.clip.length * 0.9f) : 0f;
                m_LoopSource.Play();
            }
            else if (m_Volume <= 0f && m_LoopSource.isPlaying)
            {
                m_LoopSource.Stop();
            }
        }

        private void OnPhaseChanged(SteamJetPhase phase)
        {
            var last = m_LastPhase;
            m_LastPhase = phase;

            if (m_OneShotSource == null)
            {
                return;
            }

            if (phase == SteamJetPhase.Warning && m_Warning != null)
            {
                m_OneShotSource.PlayOneShot(m_Warning);
            }
            else if (phase == SteamJetPhase.On && last == SteamJetPhase.Warning && m_Burst != null)
            {
                m_OneShotSource.PlayOneShot(m_Burst);
            }
        }

        private void OnDestroy()
        {
            m_Subscription?.Dispose();
        }
    }
}
