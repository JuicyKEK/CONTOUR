using Game.Scripts.Localization.Data;
using Game.Scripts.SettingsMenu.Data;
using UnityEngine;

namespace Game.Scripts.SettingsMenu.Core
{
    /// <summary>
    /// Настройки игрока на время запуска игры. Создаёт их главное меню, дальше они живут во всех сценах: ссылка отсюда не даёт
    /// выгрузить микшер вместе с меню. Если игру запустили в редакторе сразу с игровой сцены, <see cref="Current"/> - null и всё
    /// остаётся как в проекте, пока настройки не откроют в меню паузы.
    /// </summary>
    public class GameSettingsSession
    {
        private const string LanguageFileName = "language.json";
        private const string AudioFileName = "audio.json";
        private const string VideoFileName = "video.json";

        private GameSettingsSession(LocalizationConfig localizationConfig, AudioSettingsConfig audioConfig,
            VideoSettingsConfig videoConfig)
        {
            Language = new LanguageSettingsSection(localizationConfig,
                new JsonSettingsStorage<LanguageSettingsData>(LanguageFileName));
            Audio = new AudioSettingsSection(audioConfig, new JsonSettingsStorage<AudioSettingsData>(AudioFileName));
            Video = new VideoSettingsSection(videoConfig, new JsonSettingsStorage<VideoSettingsData>(VideoFileName),
                new DisplayService(videoConfig.CommonResolutions));
        }

        public static GameSettingsSession Current { get; private set; }

        public LanguageSettingsSection Language { get; }
        public AudioSettingsSection Audio { get; }
        public VideoSettingsSection Video { get; }

        /// <summary>
        /// При первом заходе в меню читает настройки и применяет их. Вызывать не раньше Start: громкость, поставленную в Awake,
        /// микшер затирает стартовым снимком.
        /// </summary>
        public static GameSettingsSession GetOrCreate(LocalizationConfig localizationConfig, AudioSettingsConfig audioConfig,
            VideoSettingsConfig videoConfig)
        {
            if (Current == null)
            {
                Current = new GameSettingsSession(localizationConfig, audioConfig, videoConfig);
                Current.Language.ApplySaved();
                Current.Audio.ApplySaved();
                Current.Video.ApplySaved();
            }

            return Current;
        }

        /// <summary>
        /// Возвращает графику проекта и русский язык и забывает прочитанные настройки: следующий заход в меню прочитает их
        /// заново.
        /// </summary>
        public static void Close()
        {
            Current?.Video.Dispose();
            Current?.Language.Dispose();
            Current = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnLoad()
        {
            Current = null;
        }
    }
}
