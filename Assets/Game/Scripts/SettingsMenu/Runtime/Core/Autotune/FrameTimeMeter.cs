using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Game.Scripts.SettingsMenu.Data;
using UnityEngine;

namespace Game.Scripts.SettingsMenu.Core
{
    /// <summary>
    /// Медиана времени кадра процессора и видеокарты. Если видеокарта своё время не отдаёт (в билде для этого нужна галочка
    /// Frame Timing Stats), вместо него берётся полное время кадра.
    /// </summary>
    public class FrameTimeMeter : IFrameTimeMeter
    {
        /// <summary>
        /// Меньше не бывает: иногда вместо времени видеокарты приходят сотые доли миллисекунды - это не замер.
        /// </summary>
        private const double MinGpuTime = 0.1;

        /// <summary>
        /// Больше за один кадр прогрева не засчитывается: первый кадр с новой графикой бывает долгим (видеодрайвер собирает
        /// шейдеры) и один занял бы весь прогрев.
        /// </summary>
        private const float MaxWarmupFrameSeconds = 0.1f;

        private readonly AutotuneConfig m_Config;
        private readonly FrameTiming[] m_Timings = new FrameTiming[1];
        private readonly List<float> m_CpuThreadTimes = new();
        private readonly List<float> m_GpuTimes = new();
        private readonly List<float> m_FrameTimes = new();

        public FrameTimeMeter(AutotuneConfig config)
        {
            m_Config = config;
        }

        public async UniTask<FrameTime> MeasureAsync(CancellationToken token)
        {
            float warmupTime = 0f;

            for (int i = 0; i < m_Config.WarmupFrames || warmupTime < m_Config.WarmupSeconds; i++)
            {
                // Время видеокарты приходит с опозданием на несколько кадров - старые значения уходят здесь.
                FrameTimingManager.CaptureFrameTimings();
                await UniTask.NextFrame(token);
                warmupTime += Mathf.Min(Time.unscaledDeltaTime, MaxWarmupFrameSeconds);
            }

            m_CpuThreadTimes.Clear();
            m_GpuTimes.Clear();
            m_FrameTimes.Clear();
            float elapsed = 0f;

            while (m_FrameTimes.Count < m_Config.MinSampleFrames ||
                   (elapsed < m_Config.MaxSampleSeconds &&
                    (m_FrameTimes.Count < m_Config.SampleFrames || !HasEnough(m_GpuTimes))))
            {
                FrameTimingManager.CaptureFrameTimings();
                await UniTask.NextFrame(token);

                elapsed += Time.unscaledDeltaTime;
                AddSample();
            }

            float frame = GetMedian(m_FrameTimes);
            return FrameTime.FromSample(
                frame,
                HasEnough(m_CpuThreadTimes) ? GetMedian(m_CpuThreadTimes) : frame,
                HasEnough(m_GpuTimes) ? GetMedian(m_GpuTimes) : frame);
        }

        private void AddSample()
        {
            m_FrameTimes.Add(Time.unscaledDeltaTime * 1000f);

            if (FrameTimingManager.GetLatestTimings(1, m_Timings) == 0)
            {
                return;
            }

            var timing = m_Timings[0];
            double cpuThreadTime = System.Math.Max(timing.cpuMainThreadFrameTime, timing.cpuRenderThreadFrameTime);

            if (cpuThreadTime > 0)
            {
                m_CpuThreadTimes.Add((float)cpuThreadTime);
            }

            if (timing.gpuFrameTime > MinGpuTime)
            {
                m_GpuTimes.Add((float)timing.gpuFrameTime);
            }
        }

        private bool HasEnough(List<float> times)
        {
            return times.Count >= m_Config.MinSampleFrames;
        }

        private static float GetMedian(List<float> times)
        {
            times.Sort();
            return times[times.Count / 2];
        }
    }
}
