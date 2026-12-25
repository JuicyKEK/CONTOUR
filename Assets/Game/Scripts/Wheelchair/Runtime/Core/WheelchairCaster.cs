using UnityEngine;

namespace Game.Scripts.Wheelchair.Core
{
    /// <summary>
    /// Переднее колесо на поворотной вилке: ось колеса смещена от оси вилки вперёд (+Z), и на ходу вилка поворачивается так,
    /// чтобы колесо волочилось сзади. Поворачивается не сразу, а за пройденный путь.
    /// </summary>
    public sealed class WheelchairCaster
    {
        private const float MinStep = 0.00001f;

        private readonly Transform m_Fork;
        private readonly Quaternion m_StartRotation;
        private readonly WheelchairWheel m_Wheel;
        private readonly WheelchairTrack m_Track;
        private readonly float m_TurnPath;
        private float m_Yaw;

        public WheelchairCaster(Transform fork, WheelchairWheel wheel, float turnPath)
        {
            m_Fork = fork;
            m_StartRotation = fork.localRotation;
            m_Wheel = wheel;
            m_Track = new WheelchairTrack(fork);
            m_TurnPath = turnPath;
        }

        public void Roll()
        {
            var moved = m_Track.Advance();
            float path = moved.magnitude;

            if (path < MinStep)
            {
                return;
            }

            // Вперёд вилка смотрит против движения.
            var target = Quaternion.Inverse(m_Fork.parent.rotation * m_StartRotation) * -moved;
            float targetYaw = Mathf.Atan2(target.x, target.z) * Mathf.Rad2Deg;
            m_Yaw += Mathf.DeltaAngle(m_Yaw, targetYaw) * (1f - Mathf.Exp(-path / m_TurnPath));
            m_Fork.localRotation = m_StartRotation * Quaternion.AngleAxis(m_Yaw, Vector3.up);
            m_Wheel.Roll(moved, m_Fork.forward);
        }
    }
}
