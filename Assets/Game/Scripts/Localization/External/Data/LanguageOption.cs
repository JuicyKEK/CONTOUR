using System;
using System.Collections.Generic;
using Game.Scripts.Localization.Core;
using UnityEngine;

namespace Game.Scripts.Localization.Data
{
    /// <summary>
    /// Язык в списке настроек.
    /// </summary>
    [Serializable]
    public class LanguageOption
    {
        [SerializeField] private GameLanguage m_Language;

        [Tooltip("Название на самом этом языке. Не переводится.")]
        [SerializeField] private string m_Title;

        [Tooltip("При каких языках системы ставится сам, пока игрок не выбрал другой.")]
        [SerializeField] private SystemLanguage[] m_SystemLanguages;

        public GameLanguage Language => m_Language;
        public string Title => m_Title;
        public IReadOnlyList<SystemLanguage> SystemLanguages => m_SystemLanguages;
    }
}
