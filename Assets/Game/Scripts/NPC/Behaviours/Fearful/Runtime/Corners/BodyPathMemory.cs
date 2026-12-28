using System.Collections.Generic;
using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.Fearful
{
    /// <summary>
    /// Посчитанные куски путей: при выборе убежища десятки путей идут через одни и те же углы. Помнит секунду - кресло могло
    /// встать на пути.
    /// </summary>
    public sealed class BodyPathMemory
    {
        private const float LifeSeconds = 1f;

        private readonly Dictionary<(Vector3 From, Vector3 To), (int First, int Count)> m_Legs = new();
        private readonly List<Vector3> m_LegPoints = new();
        private readonly Dictionary<(Vector3 Corner, Vector3 Away), Vector3> m_Turns = new();

        private float m_ClearedAt = float.NegativeInfinity;

        public void ForgetOld()
        {
            if (Time.time - m_ClearedAt < LifeSeconds)
            {
                return;
            }

            m_ClearedAt = Time.time;
            m_Legs.Clear();
            m_LegPoints.Clear();
            m_Turns.Clear();
        }

        /// <summary>Добавить в путь точки между from и to, если они уже посчитаны.</summary>
        public bool TryAddLeg(Vector3 from, Vector3 to, BodyPath path)
        {
            if (!m_Legs.TryGetValue((from, to), out var leg))
            {
                return false;
            }

            for (int i = 0; i < leg.Count; i++)
            {
                path.TryAdd(m_LegPoints[leg.First + i]);
            }

            return true;
        }

        /// <summary>Запомнить точки пути, начиная с first, как отрезок между from и to.</summary>
        public void KeepLeg(Vector3 from, Vector3 to, BodyPath path, int first)
        {
            m_Legs[(from, to)] = (m_LegPoints.Count, path.Count - first);

            for (int i = first; i < path.Count; i++)
            {
                m_LegPoints.Add(path.Points[i]);
            }
        }

        public bool TryGetTurn(Vector3 corner, Vector3 away, out Vector3 point) => m_Turns.TryGetValue((corner, away), out point);

        public void KeepTurn(Vector3 corner, Vector3 away, Vector3 point)
        {
            m_Turns[(corner, away)] = point;
        }
    }
}
