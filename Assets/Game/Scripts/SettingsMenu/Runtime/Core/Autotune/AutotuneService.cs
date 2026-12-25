using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Game.Scripts.SettingsMenu.Data;
using UnityEngine;

namespace Game.Scripts.SettingsMenu.Core
{
    /// <summary>
    /// Подбор графики под устройство: включает наборы по очереди, меряет их в сцене меню и отдаёт выбранный. Сам ничего не
    /// сохраняет, а по окончании возвращает сохранённые настройки.
    /// </summary>
    public class AutotuneService
    {
        private readonly VideoSettingsSection m_Video;
        private readonly IFrameTimeMeter m_Meter;

        public AutotuneService(VideoSettingsSection video, IFrameTimeMeter meter)
        {
            m_Video = video;
            m_Meter = meter;
        }

        /// <param name="draft">Настройки из окна: монитор, разрешение и режим окна берутся из них.</param>
        public async UniTask<AutotuneResult> RunAsync(VideoSettingsData draft, int targetFrameRate,
            Action<AutotuneProgress> onProgress, CancellationToken token)
        {
            var candidates = CreateCandidates();
            var selector = new AutotuneSelector(candidates, targetFrameRate, m_Video.Config.Autotune.Margin);
            int step = 0;

            try
            {
                while (selector.TryGetNext(out var candidate))
                {
                    step++;
                    onProgress(new AutotuneProgress(candidate.Title, step, candidates.Count));

                    await m_Video.ApplyAsync(CreateSettings(draft, candidate, 0), token);
                    var menuTime = await m_Meter.MeasureAsync(token);
                    selector.Report(menuTime);

                    Debug.Log($"[SettingsMenu] Замер в меню, '{candidate.Title}': процессор {menuTime.Cpu:0.00} мс, видеокарта " +
                              $"{menuTime.Gpu:0.00} мс. Прогноз для тяжёлых мест: {selector.Forecast.Total:0.00} мс.");
                }
            }
            finally
            {
                m_Video.ApplySaved();
            }

            return new AutotuneResult(selector.Current.Title, CreateSettings(draft, selector.Current, targetFrameRate),
                selector.Forecast, selector.IsTargetReached);
        }

        private static VideoSettingsData CreateSettings(VideoSettingsData draft, AutotuneCandidate candidate, int frameRateLimit)
        {
            var settings = draft.Clone();
            settings.Parameters = new List<VideoParameterValue>(candidate.Parameters);
            settings.VSync = false;
            settings.FrameRateLimit = frameRateLimit;
            return settings;
        }

        private List<AutotuneCandidate> CreateCandidates()
        {
            var candidates = new List<AutotuneCandidate>();

            for (int i = m_Video.Presets.ProjectIndex; i >= 0; i--)
            {
                AddCandidate(candidates, i, m_Video.Presets.GetTitle(i), false, m_Video.Presets.CreateValues(i));
            }

            var renderScale = m_Video.Config.Autotune.RenderScale;

            if (renderScale == null)
            {
                return candidates;
            }

            for (int level = m_Video.Presets.GetLevel(0, renderScale) - 1; level >= 0; level--)
            {
                var values = m_Video.Presets.CreateValues(0);
                values.Find(value => value.Id == renderScale.Id).Level = level;

                string title = $"{m_Video.Presets.GetTitle(0)}, {renderScale.Title.ToLower()} {renderScale.GetLevelTitle(level)}";
                AddCandidate(candidates, 0, title, true, values);
            }

            return candidates;
        }

        private void AddCandidate(List<AutotuneCandidate> candidates, int presetIndex, string title, bool isRenderScaleStep,
            List<VideoParameterValue> values)
        {
            var preset = m_Video.Config.Presets[presetIndex];
            candidates.Add(new AutotuneCandidate(title, preset.CpuFactor, preset.GpuFactor, isRenderScaleStep, values));
        }
    }
}
