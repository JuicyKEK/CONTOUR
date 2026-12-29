using System.Collections.Generic;
using UnityEngine;

namespace Game.Scripts.Workshop.Runtime.Core
{
    /// <summary>
    /// Ломаная, по которой едет вагон: точка по пройденному расстоянию. Раньше начала и дальше конца - по прямой, как шёл
    /// крайний отрезок: колёсная пара может стоять за крайней точкой.
    /// </summary>
    public sealed class TrackPath
    {
        private readonly List<Vector3> m_Points = new();
        private readonly List<float> m_Distances = new();

        public float Length => m_Distances[^1];

        public TrackPath(IEnumerable<Vector3> points)
        {
            foreach (var point in points)
            {
                float step = m_Points.Count > 0 ? Vector3.Distance(m_Points[^1], point) : 0f;

                // Две точки в одном месте не дают направления.
                if (m_Points.Count > 0 && step < 0.01f)
                {
                    continue;
                }

                m_Distances.Add(m_Points.Count > 0 ? m_Distances[^1] + step : 0f);
                m_Points.Add(point);
            }
        }

        public Vector3 GetPoint(float distance)
        {
            if (m_Points.Count < 2)
            {
                return m_Points[0];
            }

            int next = 1;

            while (next < m_Points.Count - 1 && m_Distances[next] < distance)
            {
                next++;
            }

            float share = (distance - m_Distances[next - 1]) / (m_Distances[next] - m_Distances[next - 1]);
            return Vector3.LerpUnclamped(m_Points[next - 1], m_Points[next], share);
        }
    }
}
