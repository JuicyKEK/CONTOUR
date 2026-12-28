using UnityEngine;
using UnityEngine.AI;

namespace Game.Scripts.NPC.Runtime.Core
{
    /// <summary>
    /// Путь по NavMesh между двумя местами для агента бота (не от самого бота): длина и как близко он проходит мимо другого
    /// места. Путь и углы - свои на каждый экземпляр, при подсчёте память не выделяется.
    /// </summary>
    public sealed class NpcPathMeter
    {
        // В каком радиусе (м) от места искать NavMesh бота.
        private const float SampleDistance = 2f;
        private const int MaxCorners = 64;

        private readonly NavMeshPath m_Path = new();
        private readonly Vector3[] m_Corners = new Vector3[MaxCorners];
        private int m_CornerCount;

        /// <summary>False - целого пути нет (или место вне NavMesh бота).</summary>
        public bool TryMeasure(NavMeshAgent agent, Vector3 from, Vector3 to, out float length)
        {
            length = 0f;
            m_CornerCount = 0;

            if (agent == null)
            {
                return false;
            }

            var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };

            if (!NavMesh.SamplePosition(from, out var start, SampleDistance, filter)
                || !NavMesh.SamplePosition(to, out var end, SampleDistance, filter)
                || !NavMesh.CalculatePath(start.position, end.position, filter, m_Path)
                || m_Path.status != NavMeshPathStatus.PathComplete)
            {
                return false;
            }

            int count = m_Path.GetCornersNonAlloc(m_Corners);

            // Углов больше, чем помещается, - длина вышла бы короче настоящей.
            if (count == MaxCorners)
            {
                return false;
            }

            m_CornerCount = count;

            for (int i = 1; i < count; i++)
            {
                length += Vector3.Distance(m_Corners[i - 1], m_Corners[i]);
            }

            return true;
        }

        /// <summary>
        /// Как близко (м, по полу) последний измеренный путь проходит мимо place.
        /// </summary>
        public float GetGap(Vector3 place)
        {
            float gap = float.MaxValue;

            for (int i = 1; i < m_CornerCount; i++)
            {
                var start = m_Corners[i - 1];
                var step = m_Corners[i] - start;
                var toPlace = place - start;
                step.y = 0f;
                toPlace.y = 0f;
                float part = step.sqrMagnitude > 0.0001f ? Mathf.Clamp01(Vector3.Dot(toPlace, step) / step.sqrMagnitude) : 0f;
                gap = Mathf.Min(gap, (toPlace - step * part).magnitude);
            }

            return gap;
        }
    }
}
