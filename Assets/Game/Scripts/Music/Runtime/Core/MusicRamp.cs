namespace Game.Scripts.Music.Core
{
    /// <summary>
    /// Плавное изменение громкости: от одного значения к другому между двумя моментами.
    /// </summary>
    public readonly struct MusicRamp
    {
        private readonly float m_From;
        private readonly float m_To;
        private readonly double m_StartTime;
        private readonly double m_EndTime;

        public float Target => m_To;

        public MusicRamp(float from, float to, double startTime, double endTime)
        {
            m_From = from;
            m_To = to;
            m_StartTime = startTime;
            m_EndTime = endTime;
        }

        public static MusicRamp Constant(float value)
        {
            return new MusicRamp(value, value, 0d, 0d);
        }

        public float GetValue(double time)
        {
            if (time >= m_EndTime)
            {
                return m_To;
            }

            if (time <= m_StartTime)
            {
                return m_From;
            }

            return m_From + (m_To - m_From) * (float)((time - m_StartTime) / (m_EndTime - m_StartTime));
        }
    }
}
