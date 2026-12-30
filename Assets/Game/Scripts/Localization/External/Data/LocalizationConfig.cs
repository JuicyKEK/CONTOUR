using System.Collections.Generic;
using System.Linq;
using Game.Scripts.Localization.Core;
using TMPro;
using UnityEngine;

namespace Game.Scripts.Localization.Data
{
    /// <summary>
    /// Языки игры и таблица переводов. Новый язык - число в <see cref="GameLanguage"/>, колонка в таблице и строка в списке.
    /// </summary>
    [CreateAssetMenu(fileName = "LocalizationConfig", menuName = "Game/Settings/Localization")]
    public class LocalizationConfig : ScriptableObject
    {
        [Tooltip("CSV: первая колонка - русский текст из игры, остальные - переводы.")]
        [SerializeField] private TextAsset m_Table;

        [Header("Языки, в порядке списка в настройках")]
        [SerializeField] private TextLanguageOption[] m_TextLanguages;
        [SerializeField] private LanguageOption[] m_AudioLanguages;

        [Tooltip("Для систем, языка которых нет в списках. С него же берётся текст, если перевод на нужный язык пустой.")]
        [SerializeField] private GameLanguage m_FallbackLanguage = GameLanguage.English;

        [Header("Шрифты")]
        [Tooltip("Шрифты, которыми набран текст игры: у них меняется порядок запасных.")]
        [SerializeField] private TMP_FontAsset[] m_BaseFonts;

        public TextAsset Table => m_Table;
        public IReadOnlyList<TextLanguageOption> TextLanguages => m_TextLanguages;
        public IReadOnlyList<LanguageOption> AudioLanguages => m_AudioLanguages;
        public GameLanguage FallbackLanguage => m_FallbackLanguage;
        public IReadOnlyList<TMP_FontAsset> BaseFonts => m_BaseFonts;

        /// <returns>Null - такого языка в списке нет.</returns>
        public TextLanguageOption FindTextLanguage(GameLanguage language)
        {
            return m_TextLanguages.FirstOrDefault(option => option.Language == language);
        }

        /// <returns>Null - такого языка в списке нет.</returns>
        public LanguageOption FindAudioLanguage(GameLanguage language)
        {
            return m_AudioLanguages.FirstOrDefault(option => option.Language == language);
        }

        public GameLanguage GetSystemTextLanguage(SystemLanguage systemLanguage)
        {
            return GetSystemLanguage(m_TextLanguages, systemLanguage);
        }

        public GameLanguage GetSystemAudioLanguage(SystemLanguage systemLanguage)
        {
            return GetSystemLanguage(m_AudioLanguages, systemLanguage);
        }

        private GameLanguage GetSystemLanguage(IEnumerable<LanguageOption> options, SystemLanguage systemLanguage)
        {
            var option = options.FirstOrDefault(language => language.SystemLanguages.Contains(systemLanguage));
            return option != null ? option.Language : m_FallbackLanguage;
        }
    }
}
