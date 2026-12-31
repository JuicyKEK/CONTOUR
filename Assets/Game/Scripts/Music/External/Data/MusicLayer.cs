using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Scripts.Music.Data
{
    /// <summary>
    /// Один уровень набора: слой мелодии, аплифтер перед ним и призвуки.
    /// </summary>
    [Serializable]
    public class MusicLayer
    {
        [Tooltip("Слой мелодии: петля в целых тактах. Все слои набора играют вместе с одного начала. Пусто - слоя нет.")]
        [SerializeField] private AudioClip m_Clip;
        [SerializeField, Range(0f, 1f)] private float m_Volume = 1f;

        [Header("Аплифтер")]
        [Tooltip("Нарастание перед входом этого уровня: кончается ровно там, где входит слой. Пусто - слой входит без него, но тоже " +
                 "на границе такта. Уровню 0 не нужен.")]
        [SerializeField] private AudioClip m_Riser;
        [SerializeField, Range(0f, 1f)] private float m_RiserVolume = 1f;

        [Header("Призвуки")]
        [Tooltip("Звучат поверх мелодии в случайные моменты и никогда не накладываются друг на друга. Пусто - ничего не звучит. " +
                 "Призвуки уровня слышны и на всех уровнях выше.")]
        [SerializeField] private List<AudioClip> m_Accents = new();
        [Tooltip("Чем больше, тем чаще призвуки (короче промежуток, в который попадает случайный момент).")]
        [SerializeField, Range(0f, 100f)] private float m_AccentFrequency = 50f;
        [SerializeField, Range(0f, 1f)] private float m_AccentVolume = 1f;

        public AudioClip Clip => m_Clip;
        public float Volume => m_Volume;
        public AudioClip Riser => m_Riser;
        public float RiserVolume => m_RiserVolume;
        public IReadOnlyList<AudioClip> Accents => m_Accents;
        public float AccentFrequency => m_AccentFrequency;
        public float AccentVolume => m_AccentVolume;
    }
}
