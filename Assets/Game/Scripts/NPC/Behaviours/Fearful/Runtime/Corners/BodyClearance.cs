using UnityEngine;
using UnityEngine.AI;

namespace Game.Scripts.NPC.Behaviours.Fearful
{
    /// <summary>
    /// Кратчайший путь по NavMesh идёт вплотную к стенам и углам. Здесь он отодвигается от них на ширину тела, а в проёмах
    /// уже тела идёт по середине. Оба конца пути остаются на месте: угол, где монстр прячется, у самой стены.
    /// </summary>
    public sealed class BodyClearance
    {
        // Сдвиг меньше этого (м) не нужен.
        private const float Tolerance = 0.04f;
        // За столько метров от начала пути тело отходит от стены и за столько же до конца возвращается к ней.
        private const float RampLength = 0.8f;
        // Узкий проём проходит прямо: столько метров до его середины и после.
        private const float StraightLength = 0.35f;
        // Настолько (м) дальше начала препятствия ставится точка, которая его обходит: рядом с ним, а не перед ним.
        private const float PastObstacle = 0.15f;
        // Препятствий на одном отрезке пути.
        private const int MaxObstacles = 6;
        // У угла отходит дальше, чем от ровной стены: иначе обе стены у прямого угла ближе ширины тела.
        private const float TurnScale = 1.25f;
        // Направлений, в которые отходит от угла: пути через один угол получают одну и ту же точку.
        private const int TurnDirections = 16;

        private readonly float m_HalfWidth;
        private readonly BodyPathMemory m_Memory = new();
        private readonly NavMeshPath m_NavPath = new();
        private readonly Vector3[] m_Corners = new Vector3[64];

        private NavMeshQueryFilter m_Filter;
        // На сколько отойти от края NavMesh, м: сам он уже отступает от стен на радиус агента.
        private float m_Margin;

        /// <param name="halfWidth">Сколько места нужно телу в обе стороны от середины, м.</param>
        public BodyClearance(float halfWidth)
        {
            m_HalfWidth = halfWidth;
        }

        /// <summary>
        /// Путь тела от start до target. False - целого пути нет. isWhole - отодвинуть от стен весь путь; иначе - только рядом с
        /// игроком: чтобы узнать, не держит ли он путь, остальное не нужно.
        /// </summary>
        public bool TryBuild(CornerQuery query, Vector3 start, Vector3 target, bool isWhole, BodyPath path)
        {
            path.Cut(0);

            if (!NavMesh.CalculatePath(start, target, query.Filter, m_NavPath) || m_NavPath.status != NavMeshPathStatus.PathComplete)
            {
                return false;
            }

            int count = m_NavPath.GetCornersNonAlloc(m_Corners);

            if (count == 0 || count == m_Corners.Length)
            {
                return false;
            }

            m_Memory.ForgetOld();
            SetFilter(query.Filter);
            path.TryAdd(m_Corners[0]);

            for (int i = 1; i < count; i++)
            {
                bool isLast = i == count - 1;
                bool isNear = isWhole || IsNearPlayer(query, i);
                bool isTurnNear = !isLast && (isNear || IsNearPlayer(query, i + 1));
                var to = isTurnNear ? GoAround(query, m_Corners[i - 1], m_Corners[i], m_Corners[i + 1]) : m_Corners[i];
                int first = path.Count;

                if (isNear || isTurnNear)
                {
                    AddLeg(path, to, i, i == 1, isLast);
                }

                if (!path.TryAdd(to, !isLast))
                {
                    return false;
                }

                // Дальше от стены путь прошёл бы вплотную к игроку - здесь тело идёт у самой стены.
                if (IsHeld(query, path, first) && !IsHeld(query, m_Corners[i - 1], m_Corners[i]))
                {
                    path.Cut(first);
                    path.TryAdd(m_Corners[i - 1]);

                    if (!path.TryAdd(m_Corners[i], !isLast))
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        /// <summary>
        /// Отодвигает точку от ближайшей стены на ширину тела, а где тело не помещается - на середину между стенами.
        /// </summary>
        public Vector3 MoveAside(Vector3 point, NavMeshQueryFilter filter)
        {
            SetFilter(filter);
            return MoveAside(point, Vector3.zero, out _);
        }

        private void SetFilter(NavMeshQueryFilter filter)
        {
            m_Filter = filter;
            m_Margin = Mathf.Max(0f, m_HalfWidth - NavMesh.GetSettingsByID(filter.agentTypeID).agentRadius);
        }

        private bool IsNearPlayer(CornerQuery query, int index)
        {
            return IsCloser(query, m_Corners[index - 1], m_Corners[index], query.HoldRadius + m_HalfWidth);
        }

        private static bool IsHeld(CornerQuery query, BodyPath path, int first)
        {
            for (int i = first; i < path.Count; i++)
            {
                if (IsHeld(query, path.Points[i - 1], path.Points[i]))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool IsHeld(CornerQuery query, Vector3 from, Vector3 to) => IsCloser(query, from, to, query.HoldRadius);

        private static bool IsCloser(CornerQuery query, Vector3 from, Vector3 to, float distance)
        {
            return query.Player != null && CornerPaths.DistanceToSegment(query.PlayerPosition, from, to, out _) < distance;
        }

        // Точка поворота: от угла стены туда, куда он смотрит.
        private Vector3 GoAround(CornerQuery query, Vector3 previous, Vector3 corner, Vector3 next)
        {
            var away = Direction(previous, corner) - Direction(corner, next);

            if (away.sqrMagnitude < 0.0001f)
            {
                return corner;
            }

            const float step = 2f * Mathf.PI / TurnDirections;
            float angle = Mathf.Round(Mathf.Atan2(away.x, away.z) / step) * step;
            away = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));

            if (!m_Memory.TryGetTurn(corner, away, out var point))
            {
                float distance = m_Margin * TurnScale;
                var origin = corner + away * Tolerance;

                if (NavMesh.Raycast(origin, origin + away * (distance * 2f), out var opposite, m_Filter))
                {
                    distance = opposite.distance * 0.5f;
                }

                point = MoveAside(origin + away * distance, away, out _);
                m_Memory.KeepTurn(corner, away, point);
            }

            bool isHeld = query.DistanceToPlayer(point) < query.HoldRadius && query.DistanceToPlayer(corner) >= query.HoldRadius;
            return isHeld ? corner : point;
        }

        // Точки между последней точкой пути и to. Конец отрезка по NavMesh - угол index.
        private void AddLeg(BodyPath path, Vector3 to, int index, bool isFirst, bool isLast)
        {
            var from = path.Last;

            if (m_Memory.TryAddLeg(from, to, path))
            {
                return;
            }

            int first = path.Count;
            var laneFrom = isFirst ? MoveAside(from, Vector3.zero, out _) : from;
            var laneTo = isLast ? MoveAside(to, Vector3.zero, out _) : to;
            var ramp = Direction(laneFrom, laneTo) * Mathf.Min(RampLength, Vector3.Distance(laneFrom, laneTo) * 0.4f);

            if (IsMoved(from, laneFrom))
            {
                laneFrom += ramp;
                AddIfWalkable(path, laneFrom);
            }

            bool isAtWall = IsMoved(to, laneTo);
            laneTo = isAtWall ? laneTo - ramp : laneTo;
            PassObstacles(path, laneFrom, laneTo, m_Corners[index - 1], m_Corners[index]);

            if (isAtWall)
            {
                AddIfWalkable(path, laneTo);
            }

            // Отодвинутый путь упёрся в стену - этот отрезок идёт, как проложил NavMesh.
            if (!IsWalkable(path.Last, to))
            {
                path.Cut(first);
                path.TryAdd(m_Corners[index - 1]);
                path.TryAdd(m_Corners[index]);
            }

            m_Memory.KeepLeg(from, to, path, first);
        }

        // Стены и косяки, которые на прямой от from до to ближе ширины тела, обходит дальше от них.
        private void PassObstacles(BodyPath path, Vector3 from, Vector3 to, Vector3 navFrom, Vector3 navTo)
        {
            for (int i = 0; i < MaxObstacles; i++)
            {
                float length = Vector3.Distance(from, to);

                if (length < PastObstacle * 2f || !TryFindObstacle(from, to, out float distance, out bool isWall))
                {
                    return;
                }

                float t = Mathf.Clamp01((distance + PastObstacle) / length);
                var point = Vector3.Lerp(from, to, t);
                navFrom = Vector3.Lerp(navFrom, navTo, t);
                // Прямая упёрлась в стену: место для тела ищем от пути по NavMesh, он её обходит.
                var origin = isWall ? navFrom : point;
                var aside = MoveAside(origin, isWall ? Direction(navFrom, point) : Vector3.zero, out var across);

                if (isWall || IsMoved(point, aside))
                {
                    AddPassing(path, aside, across, Direction(from, to));
                }

                from = aside;
            }
        }

        private bool TryFindObstacle(Vector3 from, Vector3 to, out float distance, out bool isWall)
        {
            var side = Vector3.Cross(Vector3.up, Direction(from, to)) * Mathf.Max(0f, m_Margin - Tolerance);
            distance = float.MaxValue;
            isWall = false;

            for (int sign = -1; sign <= 1; sign += 2)
            {
                if (NavMesh.Raycast(from + side * sign, to + side * sign, out var hit, m_Filter))
                {
                    distance = Mathf.Min(distance, hit.distance);
                }
            }

            if (distance == float.MaxValue)
            {
                return false;
            }

            if (NavMesh.Raycast(from, to, out var wall, m_Filter) && wall.distance < distance + PastObstacle)
            {
                distance = wall.distance;
                isWall = true;
            }

            return true;
        }

        // across - направление поперёк узкого проёма, ноль - места телу хватает.
        private void AddPassing(BodyPath path, Vector3 point, Vector3 across, Vector3 direction)
        {
            if (across == Vector3.zero)
            {
                AddIfWalkable(path, point);
                return;
            }

            var along = Vector3.Cross(Vector3.up, across) * StraightLength;
            along = Vector3.Dot(along, direction) < 0f ? -along : along;
            AddIfWalkable(path, point - along);
            AddIfWalkable(path, point);
            AddIfWalkable(path, point + along);
        }

        // hint - куда отойти, если точка на самом краю.
        private Vector3 MoveAside(Vector3 point, Vector3 hint, out Vector3 across)
        {
            across = Vector3.zero;

            if (!NavMesh.FindClosestEdge(point, out var edge, m_Filter) || edge.distance >= m_Margin - Tolerance)
            {
                return point;
            }

            var away = edge.distance > 0.01f ? Direction(edge.position, point) : hint != Vector3.zero ? hint : edge.normal;

            if (away.sqrMagnitude < 0.01f)
            {
                return point;
            }

            var origin = edge.position + away * Tolerance;

            if (!NavMesh.Raycast(origin, origin + away * (m_Margin * 2f - Tolerance), out var opposite, m_Filter))
            {
                return edge.position + away * m_Margin;
            }

            across = away;
            return edge.position + away * ((opposite.distance + Tolerance) * 0.5f);
        }

        private void AddIfWalkable(BodyPath path, Vector3 point)
        {
            if (IsMoved(path.Last, point) && IsWalkable(path.Last, point))
            {
                path.TryAdd(point);
            }
        }

        private bool IsWalkable(Vector3 from, Vector3 to) => !NavMesh.Raycast(from, to, out _, m_Filter);

        private static bool IsMoved(Vector3 from, Vector3 to) => (to - from).sqrMagnitude > Tolerance * Tolerance;

        private static Vector3 Direction(Vector3 from, Vector3 to)
        {
            var direction = to - from;
            direction.y = 0f;
            return direction.normalized;
        }
    }
}
