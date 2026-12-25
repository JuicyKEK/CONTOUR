using System.Collections.Generic;
using Game.Scripts.SettingsMenu.Data;
using R3;
using UnityEngine;

namespace Game.Scripts.SettingsMenu.Core
{
    /// <summary>
    /// Вкладка "Видео". Выбор в строках ничего не меняет в игре до сохранения.
    /// </summary>
    public class VideoSettingsTabViewModel : SettingsTabViewModel<VideoSettingsData>
    {
        private readonly VideoSettingsSection m_Video;
        private readonly VideoSettingsConfig m_Config;
        private readonly VideoPresetCatalog m_Presets;

        private readonly OptionRow<DisplayInfo> m_Display;
        private readonly OptionRow<Vector2Int> m_Resolution;
        private readonly OptionRow<WindowModeOption> m_WindowMode;
        private readonly OptionRow<bool> m_VSync;
        private readonly OptionRow<int> m_FrameRateLimit;
        private readonly OptionRow<int> m_Preset;
        private readonly List<OptionRow<int>> m_ParameterRows = new();
        private readonly List<IOptionRow> m_Rows = new();

        public VideoSettingsTabViewModel(VideoSettingsSection video, AutotuneService autotune) : base(video)
        {
            m_Video = video;
            m_Config = video.Config;
            m_Presets = video.Presets;

            m_Display = AddRow(new OptionRow<DisplayInfo>("Монитор", GetDisplayTitle));
            m_Resolution = AddRow(new OptionRow<Vector2Int>("Разрешение", size => $"{size.x} x {size.y}"));
            m_WindowMode = AddRow(new OptionRow<WindowModeOption>("Режим окна", mode => mode.Title));
            m_VSync = AddRow(new OptionRow<bool>("Вертикальная синхронизация", isOn => isOn ? "Включена" : "Выключена"));
            m_FrameRateLimit = AddRow(new OptionRow<int>("Ограничение FPS", GetFrameRateTitle));
            m_Preset = AddRow(new OptionRow<int>("Качество графики", m_Presets.GetTitle));

            m_WindowMode.SetValues(m_Config.WindowModes);
            m_VSync.SetValues(new[] { false, true });
            m_FrameRateLimit.SetValues(m_Config.FrameRateLimits);
            m_Preset.SetValues(GetPresetIndices());

            foreach (var parameter in m_Config.Parameters)
            {
                AddParameterRow(parameter);
            }

            // Сначала последствия выбора, потом общая проверка: порядок подписок важен.
            m_Display.Chosen.Subscribe(ShowResolutions).AddTo(Disposables);
            m_Preset.Chosen.Subscribe(ChoosePreset).AddTo(Disposables);
            m_VSync.Chosen.Subscribe(_ => RefreshFrameRateLimit()).AddTo(Disposables);

            Observable.Merge(
                    m_Display.Chosen.AsUnitObservable(),
                    m_Resolution.Chosen.AsUnitObservable(),
                    m_WindowMode.Chosen.AsUnitObservable(),
                    m_VSync.Chosen.AsUnitObservable(),
                    m_FrameRateLimit.Chosen.AsUnitObservable(),
                    m_Preset.Chosen.AsUnitObservable())
                .Subscribe(_ => RefreshHasChanges())
                .AddTo(Disposables);

            Autotune = new AutotuneViewModel(autotune, m_Config.Autotune, ReadDraft, ShowAutotuneResult);
            Revert();
        }

        public IReadOnlyList<IOptionRow> Rows => m_Rows;
        public AutotuneViewModel Autotune { get; }

        public override void Dispose()
        {
            Autotune.Dispose();
            base.Dispose();
            m_Display.Dispose();
            m_Resolution.Dispose();
            m_WindowMode.Dispose();
            m_VSync.Dispose();
            m_FrameRateLimit.Dispose();
            m_Preset.Dispose();
            m_ParameterRows.ForEach(row => row.Dispose());
        }

        protected override VideoSettingsData CreateDefaults()
        {
            // Монитор остаётся выбранным, разрешение - его собственное.
            return m_Video.CreateDefaults(m_Display.Value);
        }

        protected override VideoSettingsData ReadDraft()
        {
            var data = new VideoSettingsData
            {
                WindowMode = m_WindowMode.Value.Mode,
                VSync = m_VSync.Value,
                FrameRateLimit = m_FrameRateLimit.Value,
                Parameters = ReadParameters()
            };

            m_Video.SetDisplay(data, m_Display.Value);
            data.SetResolution(m_Resolution.Value);
            return data;
        }

        protected override void ShowDraft(VideoSettingsData data)
        {
            // Мониторы могли подключить или отключить, пока окно было закрыто.
            var displays = m_Video.Displays.GetDisplays();
            var display = m_Video.FindDisplay(data);
            m_Display.SetValues(displays);
            m_Display.Select(display);
            m_Display.SetVisible(displays.Count > 1);

            ShowResolutions(display);
            m_Resolution.Select(data.Resolution);

            m_WindowMode.Select(FindWindowMode(data.WindowMode));
            m_VSync.Select(data.VSync);
            m_FrameRateLimit.Select(data.FrameRateLimit);
            RefreshFrameRateLimit();

            for (int i = 0; i < m_ParameterRows.Count; i++)
            {
                m_ParameterRows[i].Select(VideoPresetCatalog.GetLevel(data.Parameters, m_Config.Parameters[i]));
            }

            RefreshPreset();

            // Итог прошлого подбора к другим значениям уже не относится.
            Autotune.ClearStatus();
        }

        private void ShowAutotuneResult(VideoSettingsData data)
        {
            ShowDraft(data);
            RefreshHasChanges();
        }

        private void ShowResolutions(DisplayInfo display)
        {
            m_Resolution.SetValues(m_Video.Displays.GetResolutions(display));
        }

        private void ChoosePreset(int presetIndex)
        {
            if (presetIndex != VideoPresetCatalog.CustomIndex)
            {
                for (int i = 0; i < m_ParameterRows.Count; i++)
                {
                    m_ParameterRows[i].Select(m_Presets.GetLevel(presetIndex, m_Config.Parameters[i]));
                }
            }

            RefreshPreset();
        }

        private void RefreshPreset()
        {
            m_Preset.Select(m_Presets.Find(ReadParameters()));
        }

        private void RefreshFrameRateLimit()
        {
            m_FrameRateLimit.SetInteractable(!m_VSync.Value);
        }

        private List<VideoParameterValue> ReadParameters()
        {
            var values = new List<VideoParameterValue>();

            for (int i = 0; i < m_ParameterRows.Count; i++)
            {
                values.Add(new VideoParameterValue(m_Config.Parameters[i].Id, m_ParameterRows[i].Value));
            }

            return values;
        }

        private TRow AddRow<TRow>(TRow row) where TRow : IOptionRow
        {
            m_Rows.Add(row);
            return row;
        }

        private void AddParameterRow(VideoParameter parameter)
        {
            var row = AddRow(new OptionRow<int>(parameter.Title, parameter.GetLevelTitle));
            var levels = new List<int>();

            for (int level = 0; level <= parameter.ProjectLevel; level++)
            {
                levels.Add(level);
            }

            row.SetValues(levels);
            m_ParameterRows.Add(row);

            row.Chosen
                .Subscribe(_ =>
                {
                    RefreshPreset();
                    RefreshHasChanges();
                })
                .AddTo(Disposables);
        }

        private List<int> GetPresetIndices()
        {
            var indices = new List<int>();

            for (int i = 0; i < m_Config.Presets.Count; i++)
            {
                indices.Add(i);
            }

            indices.Add(VideoPresetCatalog.CustomIndex);
            return indices;
        }

        private WindowModeOption FindWindowMode(FullScreenMode mode)
        {
            foreach (var option in m_Config.WindowModes)
            {
                if (option.Mode == mode)
                {
                    return option;
                }
            }

            return m_Config.WindowModes[0];
        }

        private string GetDisplayTitle(DisplayInfo display)
        {
            // С номером: два одинаковых монитора иначе не различить.
            return $"{m_Video.GetDisplayIndex(display) + 1}. {display.name} ({display.width} x {display.height})";
        }

        private static string GetFrameRateTitle(int frameRate)
        {
            return frameRate > 0 ? $"{frameRate} FPS" : "Без ограничения";
        }
    }
}
