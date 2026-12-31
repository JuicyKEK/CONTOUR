using UnityEngine;

namespace Game.Scripts.Houses.Runtime.Core
{
    /// <summary>
    /// Затухающие колебания около нуля: толкнули - качается всё слабее. Шаг считается точной формулой, поэтому размах и
    /// затухание не зависят от частоты кадров.
    /// </summary>
    public sealed class DampedSwing
    {
        private const float MinSeconds = 0.05f;

        private float m_Frequency = 1f;
        private float m_Damping;

        public Vector3 Value { get; private set; }
        public Vector3 Velocity { get; private set; }

        /// <summary>Размах сейчас: докуда ещё дойдёт, если больше не толкать.</summary>
        public float Envelope => Mathf.Sqrt(Value.sqrMagnitude + (Velocity + m_Damping * Value).sqrMagnitude / (m_Frequency * m_Frequency));

        /// <summary>Скорость в середине хода при размахе amplitude.</summary>
        public float GetTopSpeed(float amplitude) => amplitude * m_Frequency;

        /// <param name="period">Секунд на одно колебание туда и обратно.</param>
        /// <param name="decaySeconds">За сколько секунд размах падает до десятой части.</param>
        public void Setup(float period, float decaySeconds)
        {
            m_Frequency = 2f * Mathf.PI / Mathf.Max(MinSeconds, period);
            m_Damping = Mathf.Log(10f) / Mathf.Max(MinSeconds, decaySeconds);
        }

        public void Step(float deltaTime)
        {
            float fade = Mathf.Exp(-m_Damping * deltaTime);
            float cos = Mathf.Cos(m_Frequency * deltaTime);
            float sin = Mathf.Sin(m_Frequency * deltaTime);
            var side = (Velocity + m_Damping * Value) / m_Frequency;
            var value = fade * (Value * cos + side * sin);
            Velocity = fade * m_Frequency * (side * cos - Value * sin) - m_Damping * value;
            Value = value;
        }

        /// <summary>Шаг колебаний не около нуля, а около center (подвешенная вещь в наклонённом доме).</summary>
        public void StepAround(Vector3 center, float deltaTime)
        {
            Value -= center;
            Step(deltaTime);
            Value += center;
        }

        /// <summary>Толчок такой силы, что из покоя первый мах дойдёт ровно до peak.</summary>
        public void Push(Vector3 peak)
        {
            float peakTime = Mathf.Atan2(m_Frequency, m_Damping) / m_Frequency;
            Velocity += peak * (m_Frequency * Mathf.Exp(m_Damping * peakTime) / Mathf.Sin(m_Frequency * peakTime));
        }

        /// <summary>Размах - не больше max: гасится скорость, место не меняется, рывка нет.</summary>
        public void Limit(float max)
        {
            var side = Velocity + m_Damping * Value;
            float room = Mathf.Sqrt(Mathf.Max(0f, max * max - Value.sqrMagnitude));
            Velocity = Vector3.ClampMagnitude(side, room * m_Frequency) - m_Damping * Value;
        }

        public void Stop()
        {
            Value = Vector3.zero;
            Velocity = Vector3.zero;
        }
    }
}
