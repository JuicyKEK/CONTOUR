using System.Collections.Generic;

namespace Game.Scripts.SettingsMenu.Core
{
    /// <summary>
    /// Решение автоподбора, без самого замера: говорит, какой набор мерить следующим, и останавливается на первом, который
    /// укладывается в нужное время. Наборы идут от самого красивого к самому лёгкому.
    /// </summary>
    public class AutotuneSelector
    {
        private readonly IReadOnlyList<AutotuneCandidate> m_Candidates;
        private readonly float m_FrameBudget;

        private int m_Index;
        private bool m_IsFinished;

        /// <param name="margin">Запас: 0.15 - прогноз должен быть на 15% быстрее нужного.</param>
        public AutotuneSelector(IReadOnlyList<AutotuneCandidate> candidates, int targetFrameRate, float margin)
        {
            m_Candidates = candidates;
            m_FrameBudget = 1000f / targetFrameRate / (1f + margin);
        }

        /// <summary>
        /// Последний измеренный набор, а после окончания - выбранный.
        /// </summary>
        public AutotuneCandidate Current => m_Candidates[m_Index];

        /// <summary>
        /// Время кадра в самом тяжёлом месте игры с набором <see cref="Current"/>.
        /// </summary>
        public FrameTime Forecast { get; private set; }

        /// <summary>
        /// False после окончания - не хватает и самого лёгкого набора.
        /// </summary>
        public bool IsTargetReached { get; private set; }

        public bool TryGetNext(out AutotuneCandidate candidate)
        {
            candidate = m_IsFinished ? null : Current;
            return !m_IsFinished;
        }

        /// <param name="forecast">Время кадра в игре с набором <see cref="Current"/>.</param>
        public void Report(FrameTime forecast)
        {
            Forecast = forecast;

            bool isCpuEnough = Forecast.Cpu <= m_FrameBudget;
            bool isGpuEnough = Forecast.Gpu <= m_FrameBudget;
            IsTargetReached = isCpuEnough && isGpuEnough;

            bool isLast = m_Index == m_Candidates.Count - 1;

            // Меньший масштаб рендера процессору не помогает: незачем портить картинку, если видеокарта уже успевает.
            bool canHelpCpu = !isLast && !m_Candidates[m_Index + 1].IsRenderScaleStep;

            if (isLast || (isGpuEnough && (isCpuEnough || !canHelpCpu)))
            {
                m_IsFinished = true;
                return;
            }

            m_Index++;
        }
    }
}
