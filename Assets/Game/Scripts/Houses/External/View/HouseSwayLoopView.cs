using Game.Scripts.Houses.Runtime.Data;
using Game.Scripts.Houses.Runtime.Interfaces;
using JuicyDI;
using JuicyDI.Attributes;
using UnityEngine;

namespace Game.Scripts.Houses.View
{
    /// <summary>
    /// Скрип дома или цепей от качки: две записи по кругу, тихая и громкая, меняется только громкость - по размаху и по тому,
    /// едет дом сейчас или замер в крайней точке. Полная громкость - та, что у источника в сцене.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(158)]
    public class HouseSwayLoopView : MonoBehaviour, ISequence, IUpdateSequence
    {
        [SerializeField] private HouseSwaySettingsSO m_Settings;
        [Tooltip("Слабая качка: источник зациклен, клип назначен.")]
        [SerializeField] private AudioSource m_Low;
        [Tooltip("Сильная качка: источник зациклен, клип назначен.")]
        [SerializeField] private AudioSource m_High;

        [Header("Доля громкости")]
        [Tooltip("Слабая качка, игрок снаружи.")]
        [SerializeField, Range(0f, 1f)] private float m_LowOutside = 1f;
        [Tooltip("Сильная качка, игрок снаружи.")]
        [SerializeField, Range(0f, 1f)] private float m_HighOutside = 0.5f;
        [Tooltip("Игрок внутри дома.")]
        [SerializeField, Range(0f, 1f)] private float m_Inside = 1f;

        [Inject] private IHouseSway m_Sway;
        [Inject] private IHousesPlayerPlace m_Place;

        private float m_LowVolume;
        private float m_HighVolume;
        private float m_LowLevel;
        private float m_HighLevel;

        public void MethodInit()
        {
            m_LowVolume = m_Low.volume;
            m_HighVolume = m_High.volume;
        }

        public void MethodStart()
        {
        }

        public void CustomUpdate()
        {
            float low = Mathf.Clamp01(m_Sway.Strength / m_Settings.LowFullAt) * (m_Place.IsIndoors ? m_Inside : m_LowOutside);
            float high = Mathf.InverseLerp(m_Settings.HighFrom, m_Settings.HighTo, m_Sway.Strength) *
                         (m_Place.IsIndoors ? m_Inside : m_HighOutside);
            float step = Time.deltaTime / m_Settings.LoopRiseSeconds;
            m_LowLevel = Mathf.MoveTowards(m_LowLevel, low, step);
            m_HighLevel = Mathf.MoveTowards(m_HighLevel, high, step);

            float turn = Mathf.Lerp(m_Settings.TurnLoudness, 1f, m_Sway.SpeedShare);
            Play(m_Low, m_LowVolume * turn * m_LowLevel);
            Play(m_High, m_HighVolume * turn * m_HighLevel);
        }

        private void Play(AudioSource source, float volume)
        {
            source.volume = volume;

            if (m_Sway.IsActive == source.isPlaying)
            {
                return;
            }

            if (m_Sway.IsActive)
            {
                source.Play();
            }
            else
            {
                source.Stop();
            }
        }
    }
}
