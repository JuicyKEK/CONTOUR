using System;

namespace Game.Scripts.NPC.Behaviours.HoleFace
{
    /// <summary>
    /// "Примерно раз в столько секунд": отсчёт, каждый раз немного другой длины.
    /// </summary>
    public sealed class HoleFaceProwlTimer
    {
        private readonly float m_Seconds;
        private readonly float m_Spread;
        private readonly Func<float> m_Random;
        private float m_Left;

        /// <param name="seconds">Средняя длина отсчёта.</param>
        /// <param name="spread">Доля, на которую отсчёт бывает короче или длиннее.</param>
        /// <param name="random">Случайное число от 0 до 1.</param>
        public HoleFaceProwlTimer(float seconds, float spread, Func<float> random)
        {
            m_Seconds = seconds;
            m_Spread = spread;
            m_Random = random;
            Restart();
        }

        /// <summary>Сколько секунд осталось; меньше нуля - на столько просрочено.</summary>
        public float Left => m_Left;

        public void Tick(float deltaTime)
        {
            m_Left -= deltaTime;
        }

        public void Restart()
        {
            m_Left = m_Seconds * (1f + m_Spread * (2f * m_Random() - 1f));
        }
    }
}
