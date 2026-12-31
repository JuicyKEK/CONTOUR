using System;

namespace Game.Scripts.Music.Core
{
    /// <summary>
    /// Такты мелодии на часах звука (AudioSettings.dspTime), всё в секундах.
    /// </summary>
    public readonly struct MusicBarGrid
    {
        // Доля такта: граница, до которой осталось меньше, уже наступила - иначе из-за округления ждали бы лишний такт.
        private const double Tolerance = 1e-6;

        public double StartTime { get; }
        public double BarSeconds { get; }

        public MusicBarGrid(double startTime, double barSeconds)
        {
            StartTime = startTime;
            BarSeconds = Math.Max(0.01, barSeconds);
        }

        /// <summary>Ближайшая граница такта не раньше time.</summary>
        public double GetBoundary(double time)
        {
            double bars = Math.Ceiling((time - StartTime) / BarSeconds - Tolerance);
            return StartTime + Math.Max(0d, bars) * BarSeconds;
        }
    }
}
