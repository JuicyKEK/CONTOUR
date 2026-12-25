using UnityEngine;

namespace Game.Scripts.Wheelchair.Core
{
    /// <summary>
    /// Настроение монстра в кресле: рядом никого - спокоен, игрок подошёл - раздражён, стоит рядом долго - кричит.
    /// </summary>
    public sealed class WheelchairTemper
    {
        private readonly WheelchairMoodSettings m_Settings;
        private float m_MoodTime;
        private float m_NearTime;
        private float m_ScreamDelay;

        public WheelchairTemper(WheelchairMoodSettings settings)
        {
            m_Settings = settings;
        }

        public WheelchairMood Mood { get; private set; }

        public void Tick(float playerDistance, float deltaTime)
        {
            bool isNear = playerDistance < m_Settings.IrritateDistance;
            m_MoodTime += deltaTime;
            m_NearTime = isNear ? m_NearTime + deltaTime : 0f;
            m_ScreamDelay = Mathf.Max(0f, m_ScreamDelay - deltaTime);

            switch (Mood)
            {
                case WheelchairMood.Calm:
                    if (isNear)
                    {
                        SetMood(WheelchairMood.Irritated);
                    }

                    break;

                case WheelchairMood.Irritated:
                    if (m_NearTime >= m_Settings.ScreamAfterSeconds && m_ScreamDelay <= 0f)
                    {
                        m_ScreamDelay = m_Settings.ScreamInterval;
                        SetMood(WheelchairMood.Screaming);
                    }
                    else if (playerDistance > m_Settings.CalmDistance && m_MoodTime >= m_Settings.MinIrritatedSeconds)
                    {
                        SetMood(WheelchairMood.Calm);
                    }

                    break;

                case WheelchairMood.Screaming:
                    if (m_MoodTime >= m_Settings.ScreamSeconds)
                    {
                        SetMood(isNear ? WheelchairMood.Irritated : WheelchairMood.Calm);
                    }

                    break;
            }
        }

        /// <summary>
        /// Успокоился сразу: кресло взяли за ручки.
        /// </summary>
        public void Reset()
        {
            m_NearTime = 0f;
            SetMood(WheelchairMood.Calm);
        }

        private void SetMood(WheelchairMood mood)
        {
            Mood = mood;
            m_MoodTime = 0f;
        }
    }
}
