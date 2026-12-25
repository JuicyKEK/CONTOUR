using System;
using Game.Scripts.Wheelchair.Core;
using JuicyDI;
using JuicyDI.Attributes;
using UnityEngine;

namespace Game.Scripts.Wheelchair.View
{
    /// <summary>
    /// Качение кресла-каталки: петля, громкость и высота - по скорости колёс. Стоит - молчит.
    /// </summary>
    [JDIMonoController]
    public class WheelchairRollSoundView : WheelchairView, IUpdateSequence
    {
        private const float SilentVolume = 0.001f;

        [Tooltip("Источник с петлёй качения (Loop включён, Play On Awake выключен).")]
        [SerializeField] private AudioSource m_Source;
        [Tooltip("Wheel_L и Wheel_R: по ним считается скорость.")]
        [SerializeField] private Transform[] m_Wheels = Array.Empty<Transform>();
        [Tooltip("Медленнее этого, м/с, колёс не слышно.")]
        [SerializeField, Min(0f)] private float m_SilentSpeed = 0.1f;
        [Tooltip("Скорость колеса, м/с, при которой громкость полная.")]
        [SerializeField, Min(0.01f)] private float m_FullSpeed = 2f;
        [Tooltip("Громкость на полной скорости.")]
        [SerializeField, Range(0f, 1f)] private float m_Volume = 0.7f;
        [Tooltip("Высота звука на самом тихом ходу.")]
        [SerializeField, Range(0.1f, 2f)] private float m_MinPitch = 0.75f;
        [Tooltip("Высота звука на полной скорости.")]
        [SerializeField, Range(0.1f, 2f)] private float m_MaxPitch = 1f;
        [Tooltip("За сколько секунд звук догоняет скорость.")]
        [SerializeField, Min(0.01f)] private float m_FollowSeconds = 0.12f;

        private WheelchairRollMeter m_Meter;
        private float m_Speed;

        protected override void Bind()
        {
            m_Meter = new WheelchairRollMeter(((Component)Wheelchair).transform, m_Wheels);
        }

        public void CustomUpdate()
        {
            float deltaTime = Time.deltaTime;

            if (m_Meter == null || !isActiveAndEnabled || deltaTime <= 0f)
            {
                return;
            }

            m_Speed = Mathf.Lerp(m_Speed, m_Meter.Advance() / deltaTime, 1f - Mathf.Exp(-deltaTime / m_FollowSeconds));
            float share = Mathf.InverseLerp(m_SilentSpeed, m_FullSpeed, m_Speed);
            float volume = share * m_Volume;

            if (volume < SilentVolume)
            {
                // Pause, а не Stop: дальше петля идёт с того же места.
                if (m_Source.isPlaying)
                {
                    m_Source.Pause();
                }

                return;
            }

            m_Source.volume = volume;
            m_Source.pitch = Mathf.Lerp(m_MinPitch, m_MaxPitch, share);

            if (!m_Source.isPlaying)
            {
                m_Source.Play();
            }
        }
    }
}
