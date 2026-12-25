using System;
using UnityEngine;

namespace Game.Scripts.Audio
{
    /// <summary>
    /// Голос в одном состоянии: из чего выбирать и с какими паузами (<see cref="VoicePlayer"/>).
    /// </summary>
    [Serializable]
    public class VoiceSet
    {
        [Tooltip("Записи: звучит случайная, но не та же, что перед этим. Одна запись - звучит один раз за состояние. " +
                 "Пусто - молчит.")]
        [SerializeField] private AudioClip[] m_Clips = Array.Empty<AudioClip>();
        [Tooltip("Пауза после конца записи до следующей, секунды: случайная от Min...")]
        [SerializeField, Min(0f)] private float m_MinPause = 2f;
        [Tooltip("...до Max. Первая запись состояния звучит сразу.")]
        [SerializeField, Min(0f)] private float m_MaxPause = 5f;
        [Tooltip("Громкость.")]
        [SerializeField, Range(0f, 1f)] private float m_Volume = 1f;

        public AudioClip[] Clips => m_Clips;
        public float MinPause => m_MinPause;
        public float MaxPause => m_MaxPause;
        public float Volume => m_Volume;
    }
}
