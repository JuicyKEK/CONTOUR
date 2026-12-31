using Game.Scripts.Houses.Runtime.Data;
using UnityEngine;

namespace Game.Scripts.Houses.Runtime.Core
{
    /// <summary>
    /// Дом на цепях как маятник: качается по двум осям и немного крутится, от удара сильно, без ударов - еле-еле, всегда.
    /// Наклон - вектор: куда ушёл низ дома (x - восток, z - север), длина - градусы.
    /// </summary>
    public sealed class SwayPendulum
    {
        // Лёгкая качка - сумма волн с периодами, которые не складываются в повтор.
        private const float SecondWavePeriod = 1.618f;
        private const float SecondWaveShare = 0.35f;

        private readonly SwayMotionSettings m_Settings;
        private readonly DampedSwing m_Lean = new();
        private readonly DampedSwing m_Twist = new();
        private float m_Time;

        /// <param name="startTime">Сдвиг лёгкой качки во времени: у каждого дома свой, чтобы не качались в такт.</param>
        public SwayPendulum(SwayMotionSettings settings, float startTime = 0f)
        {
            m_Settings = settings;
            m_Time = startTime;
            Setup();
        }

        /// <summary>Размах от ударов, градусы (лёгкая качка не в счёт).</summary>
        public float HitDegrees => m_Lean.Envelope;

        /// <summary>Скорость качания от ударов, 0..1 от скорости при размахе maxDegrees.</summary>
        public float GetSpeedShare(float maxDegrees)
        {
            float top = m_Lean.GetTopSpeed(maxDegrees);
            return top > 0f ? Mathf.Clamp01(m_Lean.Velocity.magnitude / top) : 0f;
        }

        public void Step(float deltaTime)
        {
            // Настройки можно крутить в инспекторе прямо в игре.
            Setup();
            m_Time += deltaTime;
            m_Lean.Step(deltaTime);
            m_Twist.Step(deltaTime);
        }

        /// <param name="direction">Куда толкают дом (по горизонтали).</param>
        public void Hit(Vector3 direction, float degrees, float maxDegrees, float twistDegrees, float maxTwistDegrees)
        {
            direction.y = 0f;
            m_Lean.Push(direction.normalized * degrees);
            m_Lean.Limit(maxDegrees);
            m_Twist.Push(Vector3.up * twistDegrees);
            m_Twist.Limit(maxTwistDegrees);
        }

        public void Stop()
        {
            m_Lean.Stop();
            m_Twist.Stop();
        }

        /// <summary>Наклон дома без кручения. weight 0..1 - насколько качка сейчас включена.</summary>
        public Quaternion GetLean(float weight)
        {
            var breeze = new Vector3(Wave(m_Settings.BreezePeriod, 0f), 0f, Wave(m_Settings.BreezePeriod * 1.23f, 1.7f));
            return SwayRotation.FromLean((m_Lean.Value + breeze * m_Settings.BreezeDegrees) * weight);
        }

        /// <summary>Кручение дома вокруг вертикали.</summary>
        public Quaternion GetTwist(float weight)
        {
            float breeze = Wave(m_Settings.BreezePeriod * 1.9f, 0.6f) * m_Settings.BreezeTwistDegrees;
            return Quaternion.AngleAxis((m_Twist.Value.y + breeze) * weight, Vector3.up);
        }

        private void Setup()
        {
            m_Lean.Setup(m_Settings.Period, m_Settings.DecaySeconds);
            m_Twist.Setup(m_Settings.TwistPeriod, m_Settings.DecaySeconds);
        }

        private float Wave(float period, float phase)
        {
            float angle = 2f * Mathf.PI * m_Time / Mathf.Max(0.1f, period);
            return (1f - SecondWaveShare) * Mathf.Sin(angle + phase) +
                   SecondWaveShare * Mathf.Sin(angle / SecondWavePeriod + phase * 2.3f);
        }
    }
}
