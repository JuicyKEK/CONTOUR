using Game.Scripts.SettingsMenu.Data;
using UnityEngine;

namespace Game.Scripts.SettingsMenu.Core
{
    /// <summary>
    /// Громкость групп микшера. Громкость самих источников не трогает: ею управляет игра (затухание музыки и т.п.).
    /// </summary>
    public class AudioSettingsSection : SettingsSection<AudioSettingsData>
    {
        private const float SilenceDecibels = -80f;

        private readonly AudioSettingsConfig m_Config;

        public AudioSettingsSection(AudioSettingsConfig config, ISettingsStorage<AudioSettingsData> storage) : base(storage)
        {
            m_Config = config;
        }

        public override AudioSettingsData CreateDefaults()
        {
            return new AudioSettingsData
            {
                MasterVolume = m_Config.DefaultMasterVolume,
                MusicVolume = m_Config.DefaultMusicVolume,
                SfxVolume = m_Config.DefaultSfxVolume
            };
        }

        public override void Apply(AudioSettingsData data)
        {
            SetVolume(m_Config.MasterParameter, data.MasterVolume);
            SetVolume(m_Config.MusicParameter, data.MusicVolume);
            SetVolume(m_Config.SfxParameter, data.SfxVolume);
        }

        protected override void Normalize(AudioSettingsData data)
        {
            data.MasterVolume = Mathf.Clamp01(data.MasterVolume);
            data.MusicVolume = Mathf.Clamp01(data.MusicVolume);
            data.SfxVolume = Mathf.Clamp01(data.SfxVolume);
        }

        public static float ToDecibels(float volume)
        {
            return volume > 0.0001f ? 20f * Mathf.Log10(volume) : SilenceDecibels;
        }

        private void SetVolume(string parameter, float volume)
        {
            if (m_Config.Mixer == null || !m_Config.Mixer.SetFloat(parameter, ToDecibels(volume)))
            {
                Debug.LogError($"[SettingsMenu] '{m_Config.name}': не назначен микшер или в нём не открыт параметр " +
                               $"'{parameter}' - громкость не меняется.", m_Config);
            }
        }
    }
}
