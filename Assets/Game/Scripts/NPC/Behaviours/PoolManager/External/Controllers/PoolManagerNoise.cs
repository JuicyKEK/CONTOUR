using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.PoolManager.Controllers
{
    /// <summary>
    /// Шум для управляющего бассейном (PoolManagerBehaviour): вешается на вентиль слива, радио и всё, что он должен слышать.
    /// Шум есть, пока играет звук этого объекта (Audio), - коду объекта ничего звать не надо. Можно и из кода: Make() - разовый
    /// шум, SetOn(true/false) - держать шум. Управляющий слышит, если он ближе Radius (по полу).
    /// Приманка (Lure, радио) громче всего: пока звучит, он идёт к ней, когда не слышит и не видит игрока, и возвращается к ней,
    /// потеряв игрока.
    /// </summary>
    public class PoolManagerNoise : MonoBehaviour, IPoolManagerNoise
    {
        [Tooltip("На сколько метров по полу слышно этот шум управляющему. Вентиль - весь зал (40), радио - вся локация (100).")]
        [SerializeField, Min(0f)] private float m_Radius = 40f;
        [Tooltip("Приманка (радио): громче всего.")]
        [SerializeField] private bool m_Lure;
        [Tooltip("Звук, пока играет который, шум есть (скрип вентиля, радио). Пусто - AudioSource на этом объекте; нет и его - " +
                 "шум только по вызовам Make и SetOn.")]
        [SerializeField] private AudioSource m_Audio;
        [Tooltip("Откуда шум. Пусто - этот объект.")]
        [SerializeField] private Transform m_Point;
        [Tooltip("Сколько секунд длится разовый шум (Make).")]
        [SerializeField, Min(0f)] private float m_OneShotSeconds = 0.5f;

        private bool m_IsOn;
        private float m_OneShotUntil = -1f;
        private bool m_IsAudioResolved;

        public float Radius => m_Radius;
        public bool IsLure => m_Lure;
        public Vector3 Position => (m_Point != null ? m_Point : transform).position;

        /// <summary>Шум есть сейчас.</summary>
        public bool IsSounding => isActiveAndEnabled && (m_IsOn || Time.time < m_OneShotUntil || IsAudioPlaying);

        private bool IsAudioPlaying
        {
            get
            {
                if (!m_IsAudioResolved)
                {
                    m_IsAudioResolved = true;

                    if (m_Audio == null)
                    {
                        m_Audio = GetComponent<AudioSource>();
                    }
                }

                return m_Audio != null && m_Audio.isActiveAndEnabled && m_Audio.isPlaying;
            }
        }

        /// <summary>Разовый шум (One Shot Seconds).</summary>
        public void Make()
        {
            m_OneShotUntil = Time.time + m_OneShotSeconds;
        }

        /// <summary>Держать шум (true) или перестать (false); звук объекта шумит и без этого.</summary>
        public void SetOn(bool isOn)
        {
            m_IsOn = isOn;
        }
    }
}
