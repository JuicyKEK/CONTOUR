using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Game.Scripts.SettingsMenu.Data;
using R3;
using UnityEngine;

namespace Game.Scripts.SettingsMenu.Core
{
    /// <summary>
    /// Настройки видео: экран, частота кадров и графика.
    /// </summary>
    public class VideoSettingsSection : SettingsSection<VideoSettingsData>, IDisposable
    {
        private readonly VideoSettingsConfig m_Config;
        private readonly IDisplayService m_Displays;
        private readonly VideoPresetCatalog m_Presets;
        private readonly VideoQualityApplier m_Quality = new();
        private readonly int m_ProjectVSyncCount = QualitySettings.vSyncCount;

        public VideoSettingsSection(VideoSettingsConfig config, ISettingsStorage<VideoSettingsData> storage,
            IDisplayService displays) : base(storage)
        {
            m_Config = config;
            m_Displays = displays;
            m_Presets = new VideoPresetCatalog(config);
        }

        public VideoSettingsConfig Config => m_Config;
        public IDisplayService Displays => m_Displays;
        public VideoPresetCatalog Presets => m_Presets;
        public ReadOnlyReactiveProperty<CameraAntialiasing> Antialiasing => m_Quality.Antialiasing;

        public override VideoSettingsData CreateDefaults()
        {
            return CreateDefaults(m_Displays.GetCurrentDisplay());
        }

        /// <summary>
        /// Стандартные настройки: разрешение выбранного монитора, графика и VSync - как в проекте.
        /// </summary>
        public VideoSettingsData CreateDefaults(DisplayInfo display)
        {
            var data = new VideoSettingsData
            {
                WindowMode = m_Config.WindowModes[0].Mode,
                VSync = m_ProjectVSyncCount > 0,
                FrameRateLimit = m_Config.DefaultFrameRateLimit,
                Parameters = m_Presets.CreateValues(m_Presets.ProjectIndex)
            };

            SetDisplay(data, display);
            data.SetResolution(new Vector2Int(display.width, display.height));
            return data;
        }

        public override void Apply(VideoSettingsData data)
        {
            ApplyAsync(data, CancellationToken.None).Forget();
        }

        public async UniTask ApplyAsync(VideoSettingsData data, CancellationToken token)
        {
            m_Quality.Apply(GetLevels(data));

            // При включённом VSync Unity ограничение кадров не учитывает.
            QualitySettings.vSyncCount = data.VSync ? 1 : 0;
            Application.targetFrameRate = data.FrameRateLimit > 0 ? data.FrameRateLimit : -1;

            await m_Displays.ApplyAsync(FindDisplay(data), data.Resolution, data.WindowMode, token);
        }

        /// <summary>
        /// Монитор из настроек, а если его отключили - тот, на котором игра.
        /// </summary>
        public DisplayInfo FindDisplay(VideoSettingsData data)
        {
            var displays = m_Displays.GetDisplays();

            if (data.DisplayIndex >= 0 && data.DisplayIndex < displays.Count &&
                displays[data.DisplayIndex].name == data.DisplayName)
            {
                return displays[data.DisplayIndex];
            }

            foreach (var display in displays)
            {
                if (display.name == data.DisplayName)
                {
                    return display;
                }
            }

            return m_Displays.GetCurrentDisplay();
        }

        public int GetDisplayIndex(DisplayInfo display)
        {
            var displays = m_Displays.GetDisplays();

            for (int i = 0; i < displays.Count; i++)
            {
                if (displays[i].Equals(display))
                {
                    return i;
                }
            }

            return 0;
        }

        public void SetDisplay(VideoSettingsData data, DisplayInfo display)
        {
            data.DisplayName = display.name;
            data.DisplayIndex = GetDisplayIndex(display);
        }

        public void Dispose()
        {
            m_Quality.Dispose();
            QualitySettings.vSyncCount = m_ProjectVSyncCount;
        }

        protected override void Normalize(VideoSettingsData data)
        {
            data.Parameters = m_Presets.Normalize(data.Parameters);

            var display = FindDisplay(data);
            SetDisplay(data, display);

            // Монитор сменили на меньший или файл испорчен.
            if (data.Width <= 0 || data.Height <= 0 || data.Width > display.width || data.Height > display.height)
            {
                data.SetResolution(new Vector2Int(display.width, display.height));
            }
        }

        private IEnumerable<(VideoParameter, int)> GetLevels(VideoSettingsData data)
        {
            foreach (var parameter in m_Config.Parameters)
            {
                yield return (parameter, VideoPresetCatalog.GetLevel(data.Parameters, parameter));
            }
        }
    }
}
