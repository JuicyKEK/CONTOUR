using System.Collections.Generic;
using Game.Scripts.InteractionObjects.Interfaces;
using Game.Scripts.NPC.Runtime.Data;
using UnityEngine;
using UnityEngine.AI;

namespace Game.Scripts.NPC.Behaviours.Fearful
{
    /// <summary>
    /// Вопрос к выбору угла (ICornerPicker): кто ищет, где игрок, из каких углов выбирать.
    /// </summary>
    public class CornerQuery
    {
        public NavMeshAgent Agent;
        public Transform Self;
        public Transform Player;

        /// <summary>Тип бота: умеет ли открывать двери и как их искать (запертая дверь на пути - пути нет).</summary>
        public NpcTypeDefinitionSO Definition;

        public IReadOnlyList<INpcCorner> Corners;

        public INpcCorner Exclude;
        public FearfulSettings Settings;
        public EscapePassages Passages;
        public BodyClearance Clearance;
        public bool FirstRun;

        /// <summary>Путь ближе этого к игроку (м, без стены между ними) закрыт.</summary>
        public float HoldRadius;

        public FearfulEscapeArea CurrentArea => GetArea(Agent.isOnNavMesh ? Agent.nextPosition : Self.position);

        public NavMeshQueryFilter Filter => new()
        {
            agentTypeID = Agent.agentTypeID,
            areaMask = Agent.areaMask
        };

        public Vector3 PlayerPosition => Player != null ? Player.position : Self.position;

        /// <summary>Помещение, в котором эта точка; в коридоре - null.</summary>
        public FearfulEscapeArea GetArea(Vector3 point)
        {
            if (Settings.RouteSpace == null || Settings.EscapeAreas == null)
            {
                return null;
            }

            var local = Settings.RouteSpace.InverseTransformPoint(point);
            foreach (var area in Settings.EscapeAreas)
            {
                if (area != null && area.Exits != null && area.Exits.Length > 0 && area.LocalBounds.Contains(local))
                {
                    return area;
                }
            }

            return null;
        }

        public float DistanceToPlayer(Vector3 point)
        {
            var offset = point - PlayerPosition;
            offset.y = 0f;
            return offset.magnitude;
        }
    }

    /// <summary>
    /// Пути к углам по NavMesh: куда идти агенту (ближайшее к позе место NavMesh), дойдёт ли он, не пробежит ли мимо игрока
    /// и не упрётся ли в дверь, которую не откроет (NavMesh проходит сквозь двери ЖК). Проверяется путь, по которому побежит
    /// тело (BodyClearance): не вплотную к стенам.
    /// </summary>
    public static class CornerPaths
    {
        // Ближайшее место NavMesh ищется в этом радиусе от позы угла, м.
        private const float SampleDistance = 1f;
        // Игрок на другом этаже (по высоте дальше этого, м) путь не загораживает.
        private const float SameFloorHeight = 1.5f;
        // Игрок уже рядом: путь может пройти не дальше этого (м) вдоль него и не ближе к нему, чем сейчас, на столько же.
        private const float LeaveDistance = 0.7f;
        private const float LeaveApproach = 0.1f;
        // На какой высоте над путём ищется дверь, м (как NpcDoorNavigator).
        private const float DoorCastHeight = 0.9f;

        private static readonly BodyPath s_Path = new();
        private static readonly RaycastHit[] s_Hits = new RaycastHit[32];

        /// <summary>Место NavMesh у позы угла - туда идёт агент, дальше монстр встаёт в позу.</summary>
        public static bool TryGetApproach(NavMeshAgent agent, INpcCorner corner, out Vector3 point)
        {
            point = corner != null && corner.Pose != null ? corner.Pose.position : Vector3.zero;

            if (corner == null || corner.Pose == null || agent == null)
            {
                return false;
            }

            if (!NavMesh.SamplePosition(point, out var hit, SampleDistance,
                    new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask }))
            {
                return false;
            }

            point = hit.position;
            return true;
        }

        /// <summary>
        /// Агент дойдёт до угла целиком и не пробежит мимо игрока (см. TryGetSafePath для точки). approach - место NavMesh у
        /// позы угла, length - длина пути, м.
        /// </summary>
        public static bool TryGetSafePath(CornerQuery query, INpcCorner corner, out Vector3 approach, out float length)
        {
            length = 0f;
            return TryGetApproach(query.Agent, corner, out approach) && TryGetSafePath(query, approach, out length);
        }

        public static bool TryGetSafePath(CornerQuery query, Vector3 target, out float length)
        {
            return TryLeg(query, query.Self.position, target, true, out length, out _);
        }

        // Для продолжения обхода считаем путь от промежуточной точки, а не заново от агента.
        public static bool TryLeg(CornerQuery query, Vector3 start, Vector3 target, bool first,
            out float length, out bool tight)
        {
            length = 0f;
            tight = false;

            if (query.Agent == null)
            {
                return false;
            }

            // Для обеих частей применяем один и тот же фильтр агента. При выходе из позы
            // его положение на NavMesh может отличаться от положения модели.
            if (first && query.Agent.isOnNavMesh)
            {
                start = query.Agent.nextPosition;
            }

            return query.Clearance.TryBuild(query, start, target, false, s_Path) && IsSafe(query, s_Path, first, out length, out tight);
        }

        /// <summary>
        /// По этому пути можно бежать: он не проходит мимо игрока, через кресло и запертую дверь. first - путь начинается там, где
        /// монстр сейчас.
        /// </summary>
        public static bool IsSafe(CornerQuery query, BodyPath path, bool first, out float length, out bool tight)
        {
            length = 0f;
            tight = false;

            if (query.FirstRun && CrossesExcludedArea(query.Settings, path))
            {
                return false;
            }

            if (query.Passages.IsPathBlocked(query, path, first))
            {
                return false;
            }

            bool isLeaving = first;
            float current = query.DistanceToPlayer(path.Points[0]);
            // На ширину тела к игроку не подходит и так: много мелких шагов навстречу дали бы проход вплотную.
            float closest = Mathf.Max(current - LeaveApproach, Mathf.Min(current, query.Settings.BodyHalfWidth * 2f));

            for (int i = 1; i < path.Count; i++)
            {
                Vector3 a = path.Points[i - 1], b = path.Points[i];
                float start = length;
                float step = Vector3.Distance(a, b);
                length += step;
                if (query.Player == null)
                {
                    continue;
                }

                float distance = DistanceToSegment(query.PlayerPosition, a, b, out float along);
                // Если игрок уже рядом, разрешаем бежать от него - до первого поворота.
                isLeaving &= along <= 0.001f || (start + along * step <= LeaveDistance && distance >= closest);

                bool isAllowed = isLeaving;
                isLeaving &= !path.IsTurn(i);

                if (distance >= Mathf.Max(query.Settings.PassRadius, query.HoldRadius) || isAllowed)
                {
                    continue;
                }

                var nearest = Vector3.Lerp(a, b, along);
                if (HasBarrier(query, nearest))
                {
                    continue;
                }

                if (distance < query.HoldRadius)
                {
                    return false;
                }

                tight = true;
            }

            // Проверка дверей дороже проверки дистанции и нужна только для подходящих путей.
            for (int i = 1; i < path.Count; i++)
            {
                if (IsDoorBlocking(query, path.Points[i - 1], path.Points[i]))
                {
                    return false;
                }
            }

            return true;
        }

        // Проверяем весь путь, включая обходы к целям по другую сторону запретной комнаты.
        private static bool CrossesExcludedArea(FearfulSettings settings, BodyPath path)
        {
            if (settings.EscapeAreas == null || settings.RouteSpace == null)
            {
                return false;
            }

            foreach (var area in settings.EscapeAreas)
            {
                if (area == null || !area.AvoidOnFirstRun)
                {
                    continue;
                }

                Vector3 a = settings.RouteSpace.InverseTransformPoint(path.Points[0]);
                for (int i = 1; i < path.Count; i++)
                {
                    var b = settings.RouteSpace.InverseTransformPoint(path.Points[i]);
                    var segment = b - a;
                    if (area.LocalBounds.IntersectRay(new Ray(a, segment), out float hit) && hit <= segment.magnitude)
                    {
                        return true;
                    }

                    a = b;
                }
            }

            return false;
        }

        // Через стену игрок не держит проход. Игнорируем триггеры и коллайдеры обоих участников.
        private static bool HasBarrier(CornerQuery query, Vector3 point)
        {
            var start = query.PlayerPosition + Vector3.up;
            var delta = point + Vector3.up - start;
            int count = Physics.RaycastNonAlloc(start, delta.normalized, s_Hits, delta.magnitude,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var hit = s_Hits[i].transform;
                if (!hit.IsChildOf(query.Self) && !hit.IsChildOf(query.Player))
                {
                    return true;
                }
            }

            return false;
        }

        // На отрезке пути закрытая дверь, которую бот не откроет: запертая, а если открывать не умеет - любая закрытая.
        private static bool IsDoorBlocking(CornerQuery query, Vector3 from, Vector3 to)
        {
            var definition = query.Definition;

            if (definition == null)
            {
                return false;
            }

            var step = to - from;
            step.y = 0f;
            float length = step.magnitude;

            if (length < 0.01f)
            {
                return false;
            }

            int mask = definition.DoorDetectionMask.value != 0 ? definition.DoorDetectionMask.value : Physics.AllLayers;
            int count = Physics.SphereCastNonAlloc(from + Vector3.up * DoorCastHeight, definition.DoorDetectionRadius, step / length,
                s_Hits, length, mask, QueryTriggerInteraction.Collide);

            for (int i = 0; i < count; i++)
            {
                var collider = s_Hits[i].collider;

                if (collider == null || collider.transform.IsChildOf(query.Self))
                {
                    continue;
                }

                var door = collider.GetComponentInParent<IInteractionDoor>();

                if (door != null && !door.IsOpen.CurrentValue && (door.IsLocked.CurrentValue || !definition.CanOpenDoors))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Расстояние по горизонтали от точки до отрезка и где на нём ближайшая точка (0 - начало, 1 - конец); игрок на другом
        /// этаже - бесконечность.
        /// </summary>
        public static float DistanceToSegment(Vector3 point, Vector3 a, Vector3 b, out float along)
        {
            along = 0f;

            if (Mathf.Abs(point.y - a.y) > SameFloorHeight && Mathf.Abs(point.y - b.y) > SameFloorHeight)
            {
                return float.MaxValue;
            }

            var p = new Vector2(point.x, point.z);
            var from = new Vector2(a.x, a.z);
            var to = new Vector2(b.x, b.z);
            var segment = to - from;
            float lengthSquared = segment.sqrMagnitude;
            along = lengthSquared > 1e-6f ? Mathf.Clamp01(Vector2.Dot(p - from, segment) / lengthSquared) : 0f;
            return Vector2.Distance(p, from + segment * along);
        }
    }
}
