using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Game.Scripts.Localization.Core;
using Game.Scripts.SettingsMenu.Data;
using UnityEngine;

namespace Game.Scripts.SettingsMenu.Core
{
    /// <summary>
    /// Подбор графики под устройство: включает наборы по очереди, меряет их в тяжёлом месте игры и отдаёт выбранный. Сам
    /// ничего не сохраняет, а по окончании закрывает место замера и возвращает сохранённые настройки.
    /// </summary>
    public class AutotuneService
    {
        private readonly VideoSettingsSection m_Video;
        private readonly IAutotunePlace m_Place;
        private readonly IFrameTimeMeter m_Meter;

        public AutotuneService(VideoSettingsSection video, IAutotunePlace place, IFrameTimeMeter meter)
        {
            m_Video = video;
            m_Place = place;
            m_Meter = meter;
        }

        /// <param name="draft">Настройки из окна: монитор, разрешение и режим окна берутся из них.</param>
        public async UniTask<AutotuneResult> RunAsync(VideoSettingsData draft, int targetFrameRate,
            Action<AutotuneProgress> onProgress, CancellationToken token)
        {
            var config = m_Video.Config.Autotune;
            var candidates = CreateCandidates();
            var selector = new AutotuneSelector(candidates, targetFrameRate, config.Margin);
            int measuredCount = 0;

            try
            {
                await m_Place.OpenAsync(loaded => onProgress(AutotuneProgress.CreateLoading(loaded)), token);

                while (selector.TryGetNext(out var candidate))
                {
                    onProgress(AutotuneProgress.CreateMeasuring(candidate.Title, measuredCount, candidates.Count));

                    await m_Video.ApplyAsync(CreateSettings(draft, candidate, 0), token);
                    var measured = await m_Meter.MeasureAsync(token);
                    measuredCount++;
                    selector.Report(new FrameTime(measured.Cpu * config.CpuFactor, measured.Gpu * config.GpuFactor));

                    Debug.Log($"[SettingsMenu] Замер, '{candidate.Title}': процессор {measured.Cpu:0.00} мс, видеокарта " +
                              $"{measured.Gpu:0.00} мс. Прогноз для игры: {selector.Forecast.Total:0.00} мс.");
                }
            }
            finally
            {
                m_Video.ApplySaved();
                await m_Place.CloseAsync();
            }

            // Отменить могли и пока место закрывалось.
            token.ThrowIfCancellationRequested();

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
                candidates.Add(new AutotuneCandidate(m_Video.Presets.GetTitle(i), false, m_Video.Presets.CreateValues(i)));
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

                string title = Localizer.Format("{0}, масштаб рендера {1}", m_Video.Presets.GetTitle(0),
                    renderScale.GetLevelTitle(level));
                candidates.Add(new AutotuneCandidate(title, true, values));
            }

            return candidates;
        }
    }
}
