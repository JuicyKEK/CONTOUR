using System.Collections.Generic;
using Game.Scripts.NPC.Behaviours.Common;
using UnityEngine;
using UnityEngine.AI;

namespace Game.Scripts.NPC.Behaviours.Fearful
{
    public struct EscapeRoute
    {
        public INpcCorner Corner;
        public Vector3 Target;
        public Vector3? Via;

        /// <summary>Проскакивает мимо игрока: насколько близко (м). 0 - обычный путь.</summary>
        public float SlipRadius;

        public Vector3 Next => Via ?? Target;
    }

    /// <summary>
    /// Сначала ищет выход в проходные помещения. Для одного угла проверяет и кратчайший
    /// путь, и пути через проёмы. Агент получает промежуточную цель, иначе он срежет обход.
    /// </summary>
    public sealed class EscapePlanner
    {
        private struct Passage
        {
            public Vector3 Point;
            public float Length;
            public bool Tight;
        }

        private const float PlayerRunSpeed = 5f;
        // За столько попыток просвет, в который монстр проскакивает мимо игрока, сужается до Slip Radius.
        private const int SlipSteps = 2;
        // Точка сбоку от игрока - на столько (м) дальше просвета: по дороге к ней путь проходит чуть ближе.
        private const float SlipMargin = 0.25f;
        private readonly FearfulSettings m_Settings;
        private readonly EscapePointFinder m_OpenSpace;
        private readonly List<Passage> m_Passages = new();
        private readonly List<Vector3> m_LoopPoints = new();
        private readonly NavMeshPath m_PlayerPath = new();
        private readonly Vector3[] m_PathPoints = new Vector3[64];

        public EscapePlanner(FearfulSettings settings)
        {
            m_Settings = settings;
            m_OpenSpace = new EscapePointFinder(settings.EscapeMargin);
        }

        public bool TryFind(CornerQuery query, out EscapeRoute route)
        {
            route = default;
            if (query.Player == null || query.Agent == null)
            {
                return false;
            }

            var origin = query.Self.position;
            float minAway = query.DistanceToPlayer(origin) + m_Settings.EscapeMargin;
            FindPassages(query, origin);
            var area = query.CurrentArea;
            if (area != null && !TryExit(query, area, out route))
            {
                return false;
            }

            float best = float.NegativeInfinity;
            bool hasLoop = false;
            foreach (var corner in query.Corners)
            {
                if (corner == null || corner.Kind != NpcCornerKind.Peek || corner.Pose == null ||
                    !CornerPaths.TryGetApproach(query.Agent, corner, out var end) ||
                    (end - origin).sqrMagnitude < 2.25f)
                {
                    continue;
                }

                float away = query.DistanceToPlayer(end);
                bool loop = NearPassage(end);
                if (away < m_Settings.PassRadius || (!loop && (hasLoop || away < minAway)))
                {
                    continue;
                }

                if (!TryRoute(query, end, out var via, out float length, out bool tight))
                {
                    continue;
                }

                bool hidden = PlayerSightCheck.IsHiddenFromPlayer(corner.LookPoint, query.Self, query.Player);
                // Игрок может добежать до выхода первым. Для него оцениваем путь по полу,
                // чтобы не считать сплошную стену коротким путём наперерез.
                float lead = PlayerDistance(query, end, away) / PlayerRunSpeed - length / Mathf.Max(0.1f, m_Settings.FleeSpeed);
                if (away < minAway && (!hidden || lead <= 0f))
                {
                    continue;
                }

                float score = (hidden ? 30f : 0f) + (lead > 0f ? 15f : 0f)
                              + Mathf.Min(away, 20f) - length * 0.25f - (tight ? 60f : 0f);
                if ((loop && !hasLoop) || score > best)
                {
                    hasLoop = loop;
                    best = score;
                    route = new EscapeRoute { Corner = corner, Target = end, Via = via };
                }
            }

            // Если укрытия нет, бежим за проём. Точки на свободном полу нужны только вне размеченных комнат.
            if (route.Corner != null || area != null)
            {
                return true;
            }

            return m_OpenSpace.TryFind(query, out route.Target);
        }

        // Единая проверка для текущего маршрута и отмены сдачи. Изменение дистанции до
        // игрока внутри комнаты ничего не говорит о том, можно ли покинуть её.
        public bool CanLeave(CornerQuery query, FearfulEscapeArea area)
        {
            FindPassages(query, query.Self.position);
            return TryExit(query, area, out _);
        }

        /// <summary>
        /// Выходы свободны, но за спиной у игрока: проскочить мимо него там, где просвет шире.
        /// </summary>
        public bool TrySlip(CornerQuery query, out EscapeRoute route)
        {
            route = default;
            var area = query.CurrentArea;

            for (int i = 1; i <= SlipSteps; i++)
            {
                query.HoldRadius = Mathf.Lerp(m_Settings.MinPassRadius, m_Settings.SlipRadius, i / (float)SlipSteps);
                bool isFound;

                if (area != null)
                {
                    FindPassages(query, query.Self.position);
                    isFound = TryExit(query, area, out route);
                }
                else
                {
                    isFound = TryFind(query, out route);
                }

                if (isFound)
                {
                    route.SlipRadius = query.HoldRadius;
                    return true;
                }
            }

            return false;
        }

        // Первый выход, у которого нет игрока. Все рядом с ним - любой из них.
        private bool TryExit(CornerQuery query, FearfulEscapeArea area, out EscapeRoute exit)
        {
            exit = default;
            bool isFound = false;
            var space = m_Settings.RouteSpace;
            foreach (var local in area.Exits)
            {
                var point = space.TransformPoint(new Vector3(local.x, 0f, local.y));
                if (!NavMesh.SamplePosition(point, out var hit, 0.45f, query.Filter) ||
                    area.LocalBounds.Contains(space.InverseTransformPoint(hit.position)) ||
                    !TryRoute(query, hit.position, out var via, out _, out bool tight) || (tight && isFound))
                {
                    continue;
                }

                exit = new EscapeRoute { Target = hit.position, Via = via };
                isFound = true;

                if (!tight)
                {
                    break;
                }
            }

            return isFound;
        }

        // В узком углу прямой путь к позе может проходить через игрока.
        // В таком случае ищем короткий обход внутри той же комнаты.
        public bool TryFindSeatDetour(CornerQuery query, out EscapeRoute seat)
        {
            seat = default;
            var area = query.CurrentArea;
            if (area == null)
            {
                return false;
            }

            var space = m_Settings.RouteSpace;
            FindPassages(query, query.Self.position);
            float best = m_Settings.CowerSearchDistance;
            foreach (var corner in query.Corners)
            {
                if (corner == null || corner.Kind != NpcCornerKind.Cower ||
                    !CornerPaths.TryGetApproach(query.Agent, corner, out var end) ||
                    !area.LocalBounds.Contains(space.InverseTransformPoint(end)) ||
                    !TryRoute(query, end, out var via, out float length, out _) ||
                    !via.HasValue || !area.LocalBounds.Contains(space.InverseTransformPoint(via.Value)) || length > best)
                {
                    continue;
                }

                best = length;
                seat = new EscapeRoute { Corner = corner, Target = end, Via = via };
            }

            return seat.Corner != null;
        }

        private void FindPassages(CornerQuery query, Vector3 origin)
        {
            m_Passages.Clear();
            m_LoopPoints.Clear();
            if (m_Settings.RouteSpace == null || m_Settings.Bypasses == null)
            {
                return;
            }

            foreach (var local in m_Settings.Bypasses)
            {
                var point = m_Settings.RouteSpace.TransformPoint(new Vector3(local.x, 0f, local.y));
                if (NavMesh.SamplePosition(point, out var hit, 0.45f, query.Filter))
                {
                    // Прямой путь к проёму может быть перекрыт, хотя с другой стороны в него можно войти.
                    m_LoopPoints.Add(hit.position);
                    AddPassage(query, origin, hit.position);
                }
            }

            // В открытой комнате обогнуть игрока можно даже без размеченного проёма.
            Vector3 offset = origin - query.PlayerPosition;
            offset.y = 0f;
            if (offset.sqrMagnitude > 0.01f && offset.sqrMagnitude < 64f)
            {
                var side = Vector3.Cross(Vector3.up, offset.normalized);
                AddSides(query, origin, side * m_Settings.PassRadius);

                if (query.HoldRadius < m_Settings.MinPassRadius)
                {
                    AddSides(query, origin, side * (query.HoldRadius + SlipMargin));
                }
            }
        }

        private void AddSides(CornerQuery query, Vector3 origin, Vector3 side)
        {
            for (int sign = -1; sign <= 1; sign += 2)
            {
                if (NavMesh.SamplePosition(query.PlayerPosition + side * sign, out var hit, 0.8f, query.Filter))
                {
                    // У стены - на ширину тела от неё, если так ещё можно пройти мимо игрока.
                    var aside = query.Clearance.MoveAside(hit.position, query.Filter);
                    AddPassage(query, origin, query.DistanceToPlayer(aside) < query.HoldRadius ? hit.position : aside);
                }
            }
        }

        private void AddPassage(CornerQuery query, Vector3 origin, Vector3 point)
        {
            if (CornerPaths.TryLeg(query, origin, point, true, out float length, out bool tight))
            {
                m_Passages.Add(new Passage { Point = point, Length = length, Tight = tight });
            }
        }

        private bool NearPassage(Vector3 end)
        {
            foreach (var point in m_LoopPoints)
            {
                if ((end - point).sqrMagnitude < 3.5f * 3.5f)
                {
                    return true;
                }
            }

            return false;
        }

        private bool TryRoute(CornerQuery query, Vector3 target, out Vector3? via, out float length, out bool tight)
        {
            via = null;
            bool found = CornerPaths.TryLeg(query, query.Self.position, target, true, out length, out tight);
            if (found && !tight)
            {
                return true;
            }

            foreach (var p in m_Passages)
            {
                float remaining = Vector3.Distance(p.Point, target);
                if (p.Length < 1f || remaining < 1f || (found && p.Tight && !tight) ||
                    (found && (!tight || p.Tight) && p.Length + remaining >= length))
                {
                    continue;
                }

                if (!CornerPaths.TryLeg(query, p.Point, target, false, out float second, out bool close))
                {
                    continue;
                }

                bool narrow = p.Tight || close;
                float total = p.Length + second;
                if (found && ((narrow && !tight) || (narrow == tight && total >= length)))
                {
                    continue;
                }

                via = p.Point;
                length = total;
                tight = narrow;
                found = true;
            }

            return found;
        }

        private float PlayerDistance(CornerQuery query, Vector3 target, float straight)
        {
            if (!NavMesh.SamplePosition(query.PlayerPosition, out var start, 1.5f, query.Filter) ||
                !NavMesh.CalculatePath(start.position, target, query.Filter, m_PlayerPath) ||
                m_PlayerPath.status != NavMeshPathStatus.PathComplete)
            {
                return straight;
            }

            int count = m_PlayerPath.GetCornersNonAlloc(m_PathPoints);
            float length = 0f;
            for (int i = 1; i < count; i++)
            {
                length += Vector3.Distance(m_PathPoints[i - 1], m_PathPoints[i]);
            }

            return Mathf.Max(straight, length);
        }
    }
}
