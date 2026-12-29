using System;
using Game.Scripts.Basement.Controllers;
using Game.Scripts.Basement.Runtime.Core;
using Game.Scripts.Basement.Runtime.Data;
using JuicyDI;
using JuicyDI.Attributes;
using UnityEngine;

namespace Game.Scripts.Basement.View
{
    /// <summary>
    /// Вид струи (<see cref="SteamJetController"/>): частицы пара или кипятка, свет и дрожь сопла. Сила струи меняет, сколько
    /// частиц вылетает и как быстро: предупреждение - редкие плевки, которые учащаются, угасание - струя опадает.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(133)]
    public class SteamJetView : MonoBehaviour, ISequence, IUpdateSequence
    {
        [SerializeField] private SteamJetController m_Jet;

        [Header("Частицы")]
        [Tooltip("Частицы пара. Включены, если струя - пар.")]
        [SerializeField] private GameObject m_SteamRoot;
        [Tooltip("Частицы кипятка. Включены, если струя - кипяток.")]
        [SerializeField] private GameObject m_WaterRoot;
        [Tooltip("Облако на весь проход, от стены до стены: по нему видно, что струю не обойти и не проскочить под ней. Общее для пара и кипятка. Необязательно.")]
        [SerializeField] private ParticleSystem m_Fill;
        [Tooltip("Сколько частиц вылетает в предупреждении, в долях полной струи (в начале и перед ударом).")]
        [SerializeField] private Vector2 m_WarningStrength = new(0.05f, 0.3f);

        [Header("Свет")]
        [Tooltip("Слабый отсвет струи. Без теней. Необязательно.")]
        [SerializeField] private Light m_Light;
        [SerializeField, Min(0f)] private float m_LightIntensity = 0.7f;

        [Header("Дрожь")]
        [Tooltip("Что дрожит вместе со струёй (сопло, кусок трубы). Необязательно.")]
        [SerializeField] private Transform m_Shaking;
        [Tooltip("Имя пустышки в модели трубы: сопло встаёт на неё (направление струи - своё).")]
        [SerializeField] private string m_PointName = "Jet";
        [Tooltip("Насколько дрожит перед ударом, м.")]
        [SerializeField, Min(0f)] private float m_ShakeDistance = 0.006f;

        private ParticleSystem[] m_Particles = Array.Empty<ParticleSystem>();
        private float[] m_Rates = Array.Empty<float>();
        private Vector3 m_ShakingPosition;
        private float m_Seed;
        private bool m_IsPlaying;

        public void MethodInit()
        {
            bool isSteam = m_Jet == null || m_Jet.Kind == SteamJetKind.Steam;
            SetActive(m_SteamRoot, isSteam);
            SetActive(m_WaterRoot, !isSteam);

            var root = isSteam ? m_SteamRoot : m_WaterRoot;
            m_Particles = root != null ? root.GetComponentsInChildren<ParticleSystem>() : Array.Empty<ParticleSystem>();

            if (m_Fill != null)
            {
                Array.Resize(ref m_Particles, m_Particles.Length + 1);
                m_Particles[^1] = m_Fill;
            }

            m_Rates = new float[m_Particles.Length];

            for (int i = 0; i < m_Particles.Length; i++)
            {
                m_Rates[i] = m_Particles[i].emission.rateOverTimeMultiplier;
            }

            if (m_Shaking != null)
            {
                var point = MechanismParts.Find(this, null, m_PointName);

                if (point != null)
                {
                    m_Shaking.position = point.position;
                }

                m_ShakingPosition = m_Shaking.localPosition;
            }

            m_Seed = Mathf.Repeat(transform.position.x * 7.3f + transform.position.z * 3.1f, 100f);
            m_IsPlaying = true;
            Stop();
        }

        public void MethodStart()
        {
        }

        public void CustomUpdate()
        {
            if (m_Jet == null)
            {
                return;
            }

            float strength = GetStrength();

            if (strength <= 0f)
            {
                Stop();
                return;
            }

            if (!m_IsPlaying)
            {
                m_IsPlaying = true;

                foreach (var particles in m_Particles)
                {
                    particles.Play(false);
                }
            }

            for (int i = 0; i < m_Particles.Length; i++)
            {
                var emission = m_Particles[i].emission;
                emission.rateOverTimeMultiplier = m_Rates[i] * strength;
                var main = m_Particles[i].main;
                main.simulationSpeed = Mathf.Lerp(0.6f, 1f, strength);
            }

            if (m_Light != null)
            {
                m_Light.enabled = true;
                m_Light.intensity = m_LightIntensity * strength;
            }

            if (m_Shaking != null)
            {
                float shake = m_Jet.Phase.CurrentValue == SteamJetPhase.Warning
                    ? m_ShakeDistance * (0.3f + 0.7f * m_Jet.PhaseProgress)
                    : m_ShakeDistance * 0.25f * strength;
                float time = Time.time * 37f;
                m_Shaking.localPosition = m_ShakingPosition + new Vector3(
                    Mathf.PerlinNoise(m_Seed, time) - 0.5f,
                    Mathf.PerlinNoise(m_Seed + 11f, time) - 0.5f,
                    0f) * (2f * shake);
            }
        }

        private float GetStrength()
        {
            float time = Time.time;

            switch (m_Jet.Phase.CurrentValue)
            {
                case SteamJetPhase.On:
                    return 0.85f + 0.15f * Mathf.PerlinNoise(m_Seed, time * 3f);
                case SteamJetPhase.Fading:
                    float left = 1f - m_Jet.PhaseProgress;
                    return left * left * (0.7f + 0.3f * Mathf.PerlinNoise(m_Seed, time * 6f));
                case SteamJetPhase.Warning:
                    // Плевки: то есть, то нет.
                    float burst = Mathf.PerlinNoise(m_Seed, time * 9f) > 0.45f ? 1f : 0.25f;
                    return Mathf.Lerp(m_WarningStrength.x, m_WarningStrength.y, m_Jet.PhaseProgress) * burst;
                default:
                    return 0f;
            }
        }

        private void Stop()
        {
            if (!m_IsPlaying)
            {
                return;
            }

            m_IsPlaying = false;

            foreach (var particles in m_Particles)
            {
                particles.Stop(false, ParticleSystemStopBehavior.StopEmitting);
            }

            if (m_Light != null)
            {
                m_Light.enabled = false;
            }

            if (m_Shaking != null)
            {
                m_Shaking.localPosition = m_ShakingPosition;
            }
        }

        private static void SetActive(GameObject root, bool isActive)
        {
            if (root != null)
            {
                root.SetActive(isActive);
            }
        }
    }
}
