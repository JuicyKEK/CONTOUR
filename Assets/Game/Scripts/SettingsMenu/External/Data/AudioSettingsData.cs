using System;

namespace Game.Scripts.SettingsMenu.Data
{
    /// <summary>
    /// Сохраняемые настройки звука. Громкость - положение ползунка от 0 до 1.
    /// </summary>
    [Serializable]
    public class AudioSettingsData
    {
        public const int CurrentVersion = 1;

        public int Version = CurrentVersion;

        public float MasterVolume = 1f;
        public float MusicVolume = 1f;
        public float SfxVolume = 1f;
    }
}
