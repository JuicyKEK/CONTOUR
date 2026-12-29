using System.Collections.Generic;
using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.Flesh
{
    /// <summary>
    /// Где Flesh_3 недавно был: пол делится на квадратные клетки, у каждой - когда бот в ней был последний раз.
    /// Память выделяется только на новую клетку.
    /// </summary>
    public sealed class FleshVisitMemory
    {
        private readonly Dictionary<long, float> m_Visits = new();
        private readonly float m_CellSize;

        /// <param name="cellSize">Сторона клетки, м.</param>
        public FleshVisitMemory(float cellSize)
        {
            m_CellSize = Mathf.Max(0.5f, cellSize);
        }

        public void Mark(Vector3 position, float time)
        {
            m_Visits[Key(position)] = time;
        }

        /// <summary>1 - бот только что был в этой клетке, 0 - не был или был раньше forgetSeconds назад.</summary>
        public float GetFreshness(Vector3 position, float time, float forgetSeconds)
        {
            if (!m_Visits.TryGetValue(Key(position), out float visited))
            {
                return 0f;
            }

            return 1f - Mathf.Clamp01((time - visited) / Mathf.Max(0.01f, forgetSeconds));
        }

        public void Clear()
        {
            m_Visits.Clear();
        }

        private long Key(Vector3 position)
        {
            long x = Mathf.FloorToInt(position.x / m_CellSize);
            long z = Mathf.FloorToInt(position.z / m_CellSize);
            return (x << 32) ^ (z & 0xFFFFFFFFL);
        }
    }
}
