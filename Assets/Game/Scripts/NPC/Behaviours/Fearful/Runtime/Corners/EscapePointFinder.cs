using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace Game.Scripts.NPC.Behaviours.Fearful
{
    /// <summary>
    /// Куда бежать от игрока, если укрытия-угла нет: места NavMesh вокруг монстра (кольца по 12 направлениям), которые
    /// дальше от игрока, чем монстр сейчас (на Margin), до которых можно дойти, не пробегая мимо игрока и не упираясь в
    /// запертую дверь. Из таких - самое далёкое от игрока. Так он уходит по кругу в петлях (палата с двумя проёмами,
    /// коридор перед E3) и забивается вглубь комнаты-тупика, пока есть куда.
    /// Не нашлось - бежать некуда: все выходы ближе к игроку или мимо него.
    /// </summary>
    public class EscapePointFinder
    {
        private static readonly float[] s_Radii = { 4f, 8f, 12f };
        private const int Directions = 12;
        // Место NavMesh ищется в этом радиусе от точки кольца, м.
        private const float SampleDistance = 1.5f;
        // Точка на другом этаже (по высоте дальше этого, м) не годится.
        private const float SameFloorHeight = 1.5f;

        private readonly float m_Margin;
        private readonly List<Vector3> m_Candidates = new();
        private readonly List<float> m_Away = new();

        public EscapePointFinder(float margin)
        {
            m_Margin = margin;
        }

        public bool TryFind(CornerQuery query, out Vector3 point)
        {
            point = query.Self.position;

            if (query.Agent == null || !query.Agent.isActiveAndEnabled || !query.Agent.isOnNavMesh)
            {
                return false;
            }

            var origin = query.Self.position;
            float minAway = query.DistanceToPlayer(origin) + m_Margin;
            m_Candidates.Clear();
            m_Away.Clear();

            foreach (float radius in s_Radii)
            {
                for (int i = 0; i < Directions; i++)
                {
                    float angle = (i + 0.5f) * Mathf.PI * 2f / Directions;
                    var candidate = origin + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;

                    if (!NavMesh.SamplePosition(candidate, out var hit, SampleDistance, query.Agent.areaMask)
                        || Mathf.Abs(hit.position.y - origin.y) > SameFloorHeight)
                    {
                        continue;
                    }

                    float away = query.DistanceToPlayer(hit.position);

                    if (away >= minAway)
                    {
                        Insert(hit.position, away);
                    }
                }
            }

            for (int i = 0; i < m_Candidates.Count; i++)
            {
                if (CornerPaths.TryGetSafePath(query, m_Candidates[i], out _))
                {
                    point = m_Candidates[i];
                    return true;
                }
            }

            return false;
        }

        /// <summary>Точка, к которой монстр уже бежит, ещё годится: дальше от игрока, чем он, и путь к ней безопасен.</summary>
        public static bool IsStillGood(CornerQuery query, Vector3 point)
        {
            return query.DistanceToPlayer(point) >= query.DistanceToPlayer(query.Self.position)
                   && CornerPaths.TryGetSafePath(query, point, out _);
        }

        // Список кандидатов - от самого далёкого от игрока.
        private void Insert(Vector3 position, float away)
        {
            int index = m_Away.Count;

            while (index > 0 && m_Away[index - 1] < away)
            {
                index--;
            }

            m_Candidates.Insert(index, position);
            m_Away.Insert(index, away);
        }
    }
}
