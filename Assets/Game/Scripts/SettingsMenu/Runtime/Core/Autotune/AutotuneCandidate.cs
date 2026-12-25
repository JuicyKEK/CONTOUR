using System.Collections.Generic;
using Game.Scripts.SettingsMenu.Data;

namespace Game.Scripts.SettingsMenu.Core
{
    /// <summary>
    /// Набор уровней графики, который пробует автоподбор.
    /// </summary>
    public class AutotuneCandidate
    {
        public AutotuneCandidate(string title, float cpuFactor, float gpuFactor, bool isRenderScaleStep,
            IReadOnlyList<VideoParameterValue> parameters)
        {
            Title = title;
            CpuFactor = cpuFactor;
            GpuFactor = gpuFactor;
            IsRenderScaleStep = isRenderScaleStep;
            Parameters = parameters;
        }

        public string Title { get; }

        /// <summary>
        /// Во сколько раз самое тяжёлое место игры дороже меню, где идёт замер.
        /// </summary>
        public float CpuFactor { get; }
        public float GpuFactor { get; }

        /// <summary>
        /// От предыдущего набора отличается только меньшим масштабом рендера.
        /// </summary>
        public bool IsRenderScaleStep { get; }

        public IReadOnlyList<VideoParameterValue> Parameters { get; }
    }
}
