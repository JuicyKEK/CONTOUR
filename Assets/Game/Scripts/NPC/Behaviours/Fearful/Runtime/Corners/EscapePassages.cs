using System;
using System.Collections.Generic;
using Game.Scripts.Contracts;
using UnityEngine;
using UnityEngine.AI;

namespace Game.Scripts.NPC.Behaviours.Fearful
{
    /// <summary>
    /// Проёмы комнат и кресло-каталка: какой проём ею перегорожен и пройдёт ли тело мимо неё. Считается по месту самого
    /// кресла, а не по вырезу в NavMesh: вырез появляется, только когда оно постояло, и широкий проём целиком не закрывает.
    /// Кресло в коридоре рядом с широким проёмом его не закрывает.
    /// </summary>
    public sealed class EscapePassages
    {
        // Кресло и двойняшки на одном этаже, если по высоте между ними меньше этого, м.
        private const float SameFloorHeight = 1.5f;
        // Кресло стоит в проёме, если от него до линии стены не больше этого, м: в коридоре вплотную к проёму - тоже.
        private const float WallReach = 0.6f;
        // Кресло на самой линии стены (с таким запасом, м): оно в проёме, а не в коридоре возле него.
        private const float InsideReach = 0.1f;
        // Заехало в проём меньше чем на столько (м) - не перегородило.
        private const float MinOverlap = 0.4f;
        // Путь ближе этого к креслу (м) идёт сквозь него: на столько же NavMesh отступает от стен.
        private const float BodyRadius = 0.15f;
        // Между креслом и стеной тело проходит, если щель не уже этой доли его ширины.
        private const float SqueezeScale = 0.9f;
        private const int FootprintCorners = 4;

        private readonly FearfulSettings m_Settings;
        private readonly Func<IPassageBlocker> m_Blocker;
        private readonly List<FearfulPassage> m_Passages = new();
        private readonly List<FearfulEscapeArea> m_Areas = new();
        private readonly Vector2[] m_Corners = new Vector2[FootprintCorners];

        public EscapePassages(FearfulSettings settings, Func<IPassageBlocker> blocker)
        {
            m_Settings = settings;
            m_Blocker = blocker;

            if (settings.EscapeAreas == null)
            {
                return;
            }

            foreach (var area in settings.EscapeAreas)
            {
                if (area?.Passages == null)
                {
                    continue;
                }

                foreach (var passage in area.Passages)
                {
                    m_Passages.Add(passage);
                    m_Areas.Add(area);
                }
            }
        }

        /// <summary>
        /// Какие проёмы сейчас перегорожены, по биту на проём: сменилось - пути пора проверить заново.
        /// </summary>
        public int ClosedMask { get; private set; }

        /// <summary>
        /// Посмотреть, где кресло. Раз в кадр.
        /// </summary>
        public void Refresh()
        {
            ClosedMask = 0;

            if (!TryGetBlocker(out var blocker) || !TryFindCorners(blocker))
            {
                return;
            }

            for (int i = 0; i < m_Passages.Count; i++)
            {
                if (IsClosed(m_Passages[i]))
                {
                    ClosedMask |= 1 << i;
                }
            }
        }

        /// <summary>
        /// Один из выходов помещения перегорожен креслом.
        /// </summary>
        public bool HasClosed(FearfulEscapeArea area) => area != null && CountOpen(area) < area.Passages.Length;

        /// <summary>
        /// Сколько выходов помещения не перегорожено креслом.
        /// </summary>
        public int CountOpen(FearfulEscapeArea area)
        {
            int count = 0;

            for (int i = 0; i < m_Areas.Count; i++)
            {
                if (m_Areas[i] == area && (ClosedMask & (1 << i)) == 0)
                {
                    count++;
                }
            }

            return count;
        }

        /// <summary>
        /// Путь идёт сквозь кресло, через перегороженный им проём или в щель рядом с ним, куда тело не поместится. isFirst -
        /// путь начинается там, где монстр сейчас.
        /// </summary>
        public bool IsPathBlocked(CornerQuery query, BodyPath path, bool isFirst)
        {
            if (!TryGetBlocker(out var blocker))
            {
                return false;
            }

            bool isLeaving = isFirst;

            for (int i = 1; i < path.Count; i++)
            {
                var from = path.Points[i - 1];
                var to = path.Points[i];

                if (CrossesBlocker(blocker, from, to, isFirst && i == 1) || CrossesClosedPassage(from, to) ||
                    IsTooNarrow(query, blocker, from, to, ref isLeaving))
                {
                    return true;
                }
            }

            return false;
        }

        private bool TryGetBlocker(out IPassageBlocker blocker)
        {
            blocker = m_Blocker?.Invoke();
            return blocker != null && blocker.IsBlocking && m_Settings.RouteSpace != null;
        }

        // Углы кресла на полу, в осях маршрута. False - кресло на другом этаже.
        private bool TryFindCorners(IPassageBlocker blocker)
        {
            var box = blocker.Footprint;

            for (int i = 0; i < m_Corners.Length; i++)
            {
                var corner = GetCorner(box, i, 0f);
                corner = m_Settings.RouteSpace.InverseTransformPoint(blocker.Root.TransformPoint(corner));

                if (Mathf.Abs(corner.y) > SameFloorHeight)
                {
                    return false;
                }

                m_Corners[i] = new Vector2(corner.x, corner.z);
            }

            return true;
        }

        private static Vector3 GetCorner(Bounds box, int index, float height)
        {
            return new Vector3(index % 2 == 0 ? box.min.x : box.max.x, height, index < 2 ? box.min.z : box.max.z);
        }

        private bool IsClosed(FearfulPassage passage)
        {
            var along = passage.To - passage.From;
            float width = along.magnitude;

            if (width < 0.01f)
            {
                return false;
            }

            along /= width;
            var across = new Vector2(-along.y, along.x);
            float left = float.MaxValue, right = float.MinValue, near = float.MaxValue, far = float.MinValue;

            foreach (var corner in m_Corners)
            {
                var offset = corner - passage.From;
                float x = Vector2.Dot(offset, along);
                float z = Vector2.Dot(offset, across);
                left = Mathf.Min(left, x);
                right = Mathf.Max(right, x);
                near = Mathf.Min(near, z);
                far = Mathf.Max(far, z);
            }

            if (near > WallReach || far < -WallReach)
            {
                return false;
            }

            bool isInside = near <= InsideReach && far >= -InsideReach;
            float gap = isInside ? m_Settings.BlockerGap : m_Settings.BodyHalfWidth * 2f;
            float overlap = Mathf.Min(right, width) - Mathf.Max(left, 0f);
            return overlap >= Mathf.Min(MinOverlap, width * 0.5f) && left <= gap && width - right <= gap;
        }

        private static bool CrossesBlocker(IPassageBlocker blocker, Vector3 from, Vector3 to, bool isFirst)
        {
            var a = blocker.Root.InverseTransformPoint(from);
            var b = blocker.Root.InverseTransformPoint(to);

            if (Mathf.Abs(a.y) > SameFloorHeight && Mathf.Abs(b.y) > SameFloorHeight)
            {
                return false;
            }

            var box = blocker.Footprint;
            box.Expand(new Vector3(BodyRadius * 2f, 0f, BodyRadius * 2f));
            a.y = box.center.y;
            b.y = box.center.y;

            // Уже вплотную к креслу: от него отойти можно, а сквозь него - нет.
            if (isFirst && box.Contains(a))
            {
                box = blocker.Footprint;

                if (box.Contains(a))
                {
                    return false;
                }
            }

            var step = b - a;
            float length = step.magnitude;
            return length > 0.001f && box.IntersectRay(new Ray(a, step), out float hit) && hit <= length;
        }

        // Щель между креслом и стеной там, где путь к креслу ближе всего. Монстр уже рядом с креслом - отойти от него может.
        private bool IsTooNarrow(CornerQuery query, IPassageBlocker blocker, Vector3 from, Vector3 to, ref bool isLeaving)
        {
            float distance = GetDistance(blocker, from, to, out var edge, out float along);
            float width = m_Settings.BodyHalfWidth * 2f * SqueezeScale;
            isLeaving &= along <= 0.001f;

            if (isLeaving || distance >= width)
            {
                return false;
            }

            var place = Vector3.Lerp(from, to, along);
            var away = place - edge;
            away.y = 0f;
            float needed = width - distance - NavMesh.GetSettingsByID(query.Agent.agentTypeID).agentRadius;
            return needed > 0f && NavMesh.Raycast(place, place + away.normalized * needed, out _, query.Filter);
        }

        // Сколько метров от отрезка пути до кресла: edge - ближайшее место кресла, along - ближайшее место отрезка (0 - начало).
        private static float GetDistance(IPassageBlocker blocker, Vector3 from, Vector3 to, out Vector3 edge, out float along)
        {
            edge = default;
            along = 0f;
            var a = blocker.Root.InverseTransformPoint(from);
            var b = blocker.Root.InverseTransformPoint(to);

            if (Mathf.Abs(a.y) > SameFloorHeight && Mathf.Abs(b.y) > SameFloorHeight)
            {
                return float.MaxValue;
            }

            var box = blocker.Footprint;
            a.y = box.center.y;
            b.y = box.center.y;
            float best = float.MaxValue;

            // Концы отрезка до коробки кресла, потом её углы до отрезка.
            for (int i = 0; i < 2 + FootprintCorners; i++)
            {
                float t = i;
                var side = i < 2 ? box.ClosestPoint(i == 0 ? a : b) : GetCorner(box, i - 2, box.center.y);

                if (i >= 2)
                {
                    CornerPaths.DistanceToSegment(side, a, b, out t);
                }

                float distance = Vector3.Distance(Vector3.Lerp(a, b, t), side);

                if (distance < best)
                {
                    best = distance;
                    edge = side;
                    along = t;
                }
            }

            edge = blocker.Root.TransformPoint(edge);
            return best;
        }

        private bool CrossesClosedPassage(Vector3 from, Vector3 to)
        {
            if (ClosedMask == 0)
            {
                return false;
            }

            var a = ToFloor(from);
            var b = ToFloor(to);

            for (int i = 0; i < m_Passages.Count; i++)
            {
                if ((ClosedMask & (1 << i)) != 0 && AreCrossed(a, b, m_Passages[i].From, m_Passages[i].To))
                {
                    return true;
                }
            }

            return false;
        }

        private Vector2 ToFloor(Vector3 point)
        {
            var local = m_Settings.RouteSpace.InverseTransformPoint(point);
            return new Vector2(local.x, local.z);
        }

        private static bool AreCrossed(Vector2 a, Vector2 b, Vector2 c, Vector2 d)
        {
            return Side(a, b, c) * Side(a, b, d) < 0f && Side(c, d, a) * Side(c, d, b) < 0f;
        }

        // Знак - с какой стороны от прямой from-to лежит точка.
        private static float Side(Vector2 from, Vector2 to, Vector2 point)
        {
            return (to.x - from.x) * (point.y - from.y) - (to.y - from.y) * (point.x - from.x);
        }
    }
}
