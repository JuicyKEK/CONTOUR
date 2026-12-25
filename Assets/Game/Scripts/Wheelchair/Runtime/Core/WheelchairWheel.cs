using UnityEngine;

namespace Game.Scripts.Wheelchair.Core
{
    /// <summary>
    /// Колесо, которое крутится вокруг своей оси X от пройденного пути.
    /// </summary>
    public sealed class WheelchairWheel
    {
        private readonly Transform m_Wheel;
        private readonly Quaternion m_StartRotation;
        private readonly float m_Radius;
        private float m_Angle;

        public WheelchairWheel(Transform wheel, float radius)
        {
            m_Wheel = wheel;
            m_StartRotation = wheel.localRotation;
            m_Radius = radius;
        }

        /// <summary>
        /// Колесо сдвинулось на moved, а катится вдоль forward.
        /// </summary>
        public void Roll(Vector3 moved, Vector3 forward)
        {
            m_Angle = Mathf.Repeat(m_Angle + Vector3.Dot(moved, forward) / m_Radius * Mathf.Rad2Deg, 360f);
            m_Wheel.localRotation = m_StartRotation * Quaternion.AngleAxis(m_Angle, Vector3.right);
        }
    }
}
