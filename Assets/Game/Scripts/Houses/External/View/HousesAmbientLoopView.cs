using Game.Scripts.Houses.Runtime.Interfaces;
using JuicyDI;
using JuicyDI.Attributes;
using UnityEngine;

namespace Game.Scripts.Houses.View
{
    /// <summary>
    /// Фоновая петля (ветер), которую снаружи и внутри дома слышно с разной громкостью. Впадина - тоже снаружи: внутри
    /// только этажи. Игрок ушёл из локации - петля плавно стихает.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(158)]
    public class HousesAmbientLoopView : MonoBehaviour, ISequence, IUpdateSequence
    {
        [Tooltip("Источник зациклен, клип назначен. Громкость ведёт этот класс.")]
        [SerializeField] private AudioSource m_Source;
        [Tooltip("Громкость, пока игрок снаружи: уступы, впадины, балкон у двери.")]
        [SerializeField, Range(0f, 1f)] private float m_OutsideVolume = 0.5f;
        [Tooltip("Громкость, пока игрок на этаже.")]
        [SerializeField, Range(0f, 1f)] private float m_InsideVolume;
        [Tooltip("За сколько секунд громкость переходит от одной к другой.")]
        [SerializeField, Min(0.01f)] private float m_FadeSeconds = 0.5f;

        [Inject] private IHousesPlayerPlace m_Place;

        private float m_LoudestVolume;

        public void MethodInit()
        {
            m_LoudestVolume = Mathf.Max(m_OutsideVolume, m_InsideVolume);
            m_Source.volume = 0f;
        }

        public void MethodStart()
        {
        }

        public void CustomUpdate()
        {
            float volume = !m_Place.IsInArea ? 0f : m_Place.IsIndoors ? m_InsideVolume : m_OutsideVolume;
            m_Source.volume = Mathf.MoveTowards(m_Source.volume, volume, m_LoudestVolume * Time.deltaTime / m_FadeSeconds);

            if (m_Place.IsInArea && !m_Source.isPlaying)
            {
                m_Source.Play();
            }
            else if (!m_Place.IsInArea && m_Source.isPlaying && m_Source.volume <= 0f)
            {
                m_Source.Stop();
            }
        }
    }
}
