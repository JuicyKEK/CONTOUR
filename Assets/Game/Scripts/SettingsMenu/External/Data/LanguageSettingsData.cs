using System;
using Game.Scripts.Localization.Core;

namespace Game.Scripts.SettingsMenu.Data
{
    /// <summary>
    /// Сохраняемый выбор языков. В файле язык записан числом.
    /// </summary>
    [Serializable]
    public class LanguageSettingsData
    {
        public const int CurrentVersion = 1;

        public int Version = CurrentVersion;

        public GameLanguage TextLanguage;
        public GameLanguage AudioLanguage;
    }
}
