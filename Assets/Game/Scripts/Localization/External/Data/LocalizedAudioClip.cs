using System;
using Game.Scripts.Localization.Core;
using UnityEngine;

namespace Game.Scripts.Localization.Data
{
    /// <summary>
    /// Одна запись на разных языках.
    /// </summary>
    [Serializable]
    public class LocalizedAudioClip
    {
        [Serializable]
        private class Entry
        {
            public GameLanguage Language;
            public AudioClip Clip;
        }

        [Tooltip("Если нужного языка нет, играет первый.")]
        [SerializeField] private Entry[] m_Clips = Array.Empty<Entry>();

        /// <returns>Null - записей нет совсем.</returns>
        public AudioClip GetClip(GameLanguage language)
        {
            foreach (var entry in m_Clips)
            {
                if (entry.Language == language && entry.Clip != null)
                {
                    return entry.Clip;
                }
            }

            return m_Clips.Length > 0 ? m_Clips[0].Clip : null;
        }
    }
}
