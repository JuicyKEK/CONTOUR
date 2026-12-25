using UnityEngine;

namespace Game.Scripts.Wheelchair.Core
{
    /// <summary>
    /// Сколько точка кресла (колесо) прошла по полу с прошлого раза. Большой скачок - кресло переставили, а не прокатили.
    /// </summary>
    public sealed class WheelchairTrack
    {
        private const float MaxStep = 0.5f;

        private readonly Transform m_Point;
        private Vector3 m_LastPosition;

        public WheelchairTrack(Transform point)
        {
            m_Point = point;
            m_LastPosition = point.position;
        }

        public Vector3 Advance()
        {
            var position = m_Point.position;
            var moved = position - m_LastPosition;
            m_LastPosition = position;
            moved.y = 0f;
            return moved.sqrMagnitude > MaxStep * MaxStep ? Vector3.zero : moved;
        }
    }
}
