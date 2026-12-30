using System;
using Game.Scripts.Localization.Core;
using Game.Scripts.Localization.Data;
using Game.Scripts.SettingsMenu.Data;
using UnityEngine;

namespace Game.Scripts.SettingsMenu.Core
{
    /// <summary>
    /// Языки текста и озвучки. Стандартный - язык системы, поэтому при первом запуске ставится он, а после сохранения -
    /// выбор игрока.
    /// </summary>
    public class LanguageSettingsSection : SettingsSection<LanguageSettingsData>, IDisposable
    {
        private readonly LocalizationConfig m_Config;
        private readonly LocalizedFonts m_Fonts;

        public LanguageSettingsSection(LocalizationConfig config, ISettingsStorage<LanguageSettingsData> storage) : base(storage)
        {
            m_Config = config;
            m_Fonts = new LocalizedFonts(config.BaseFonts);
        }

        public LocalizationConfig Config => m_Config;

        public override LanguageSettingsData CreateDefaults()
        {
            return new LanguageSettingsData
            {
                TextLanguage = m_Config.GetSystemTextLanguage(Application.systemLanguage),
                AudioLanguage = m_Config.GetSystemAudioLanguage(Application.systemLanguage)
            };
        }

        public override void Apply(LanguageSettingsData data)
        {
            Localizer.SetAudioLanguage(data.AudioLanguage);

            // Таблица разбирается, только когда язык текста и правда сменился.
            if (data.TextLanguage != Localizer.TextLanguage.CurrentValue)
            {
                var language = m_Config.FindTextLanguage(data.TextLanguage);
                m_Fonts.SetFirstFallback(language.FirstFallbackFont);
                Localizer.SetTextLanguage(language.Language, CreateTable(language));
            }
        }

        /// <summary>
        /// Возвращает русский язык и порядок шрифтов проекта.
        /// </summary>
        public void Dispose()
        {
            m_Fonts.Dispose();
            Localizer.SetTextLanguage(GameLanguage.Russian, null);
            Localizer.SetAudioLanguage(GameLanguage.Russian);
        }

        protected override void Normalize(LanguageSettingsData data)
        {
            var defaults = CreateDefaults();

            if (m_Config.FindTextLanguage(data.TextLanguage) == null)
            {
                data.TextLanguage = defaults.TextLanguage;
            }

            if (m_Config.FindAudioLanguage(data.AudioLanguage) == null)
            {
                data.AudioLanguage = defaults.AudioLanguage;
            }
        }

        private TranslationTable CreateTable(TextLanguageOption language)
        {
            if (language.Language == GameLanguage.Russian)
            {
                return null;
            }

            var fallback = m_Config.FindTextLanguage(m_Config.FallbackLanguage);
            var table = new TranslationTable(m_Config.Table.text, language.Column, fallback.Column);

            // Названия языков в списках уже написаны на них самих.
            foreach (var option in m_Config.TextLanguages)
            {
                table.AddUntranslated(option.Title);
            }

            foreach (var option in m_Config.AudioLanguages)
            {
                table.AddUntranslated(option.Title);
            }

            return table;
        }
    }
}
