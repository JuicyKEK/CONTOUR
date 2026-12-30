using System;

namespace Game.Scripts.Music.Core
{
    /// <summary>
    /// Пауза между призвуками одного уровня. «Частота призвуков» 0-100 задаёт ширину промежутка, в который попадает случайный
    /// момент: чем она выше, тем промежуток уже и призвуки чаще.
    /// </summary>
    public static class MusicAccentRange
    {
        // Секунды от конца одного призвука до начала следующего: сначала эта пауза, потом случайный момент в промежутке.
        public const double Pause = 2d;

        private const double WidestSeconds = 120d;
        private const double NarrowestSeconds = 6d;

        public static double GetWidth(float frequency)
        {
            double share = Math.Min(100d, Math.Max(0d, frequency)) / 100d;
            return WidestSeconds * Math.Pow(NarrowestSeconds / WidestSeconds, share);
        }
    }
}
