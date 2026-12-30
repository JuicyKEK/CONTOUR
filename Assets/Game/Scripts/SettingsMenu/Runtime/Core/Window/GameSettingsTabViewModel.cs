using System.Collections.Generic;
using Game.Scripts.Localization.Data;
using Game.Scripts.SettingsMenu.Data;
using R3;

namespace Game.Scripts.SettingsMenu.Core
{
    /// <summary>
    /// Вкладка "Настройки игры". Язык меняется только после сохранения.
    /// </summary>
    public class GameSettingsTabViewModel : SettingsTabViewModel<LanguageSettingsData>
    {
        private readonly LocalizationConfig m_Config;
        private readonly OptionRow<TextLanguageOption> m_TextLanguage;
        private readonly OptionRow<LanguageOption> m_AudioLanguage;

        public GameSettingsTabViewModel(LanguageSettingsSection language) : base(language)
        {
            m_Config = language.Config;

            m_TextLanguage = new OptionRow<TextLanguageOption>("Язык текста", option => option.Title);
            m_AudioLanguage = new OptionRow<LanguageOption>("Язык озвучки", option => option.Title);
            Rows = new IOptionRow[] { m_TextLanguage, m_AudioLanguage };

            m_TextLanguage.SetValues(m_Config.TextLanguages);
            m_AudioLanguage.SetValues(m_Config.AudioLanguages);

            Observable.Merge(m_TextLanguage.Chosen.AsUnitObservable(), m_AudioLanguage.Chosen.AsUnitObservable())
                .Subscribe(_ => RefreshHasChanges())
                .AddTo(Disposables);

            Revert();
        }

        public IReadOnlyList<IOptionRow> Rows { get; }

        public override void Dispose()
        {
            base.Dispose();
            m_TextLanguage.Dispose();
            m_AudioLanguage.Dispose();
        }

        protected override LanguageSettingsData ReadDraft()
        {
            return new LanguageSettingsData
            {
                TextLanguage = m_TextLanguage.Value.Language,
                AudioLanguage = m_AudioLanguage.Value.Language
            };
        }

        protected override void ShowDraft(LanguageSettingsData data)
        {
            m_TextLanguage.Select(m_Config.FindTextLanguage(data.TextLanguage));
            m_AudioLanguage.Select(m_Config.FindAudioLanguage(data.AudioLanguage));
        }
    }
}
