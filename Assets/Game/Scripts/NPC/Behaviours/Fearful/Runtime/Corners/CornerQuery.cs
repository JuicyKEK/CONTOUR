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

        /// <summary>Угол, к которому монстр уже бежит: пока он подходит, его и оставить.</summary>
        public INpcCorner Keep;

        /// <summary>Путь не должен проходить ближе этого к игроку, м ("через игрока").</summary>
        public float PassRadius;

        public Vector3 PlayerPosition => Player != null ? Player.position : Self.position;

        public float DistanceToPlayer(Vector3 point)
        {
            var offset = point - PlayerPosition;
            offset.y = 0f;
            return offset.magnitude;
        }
    }

    /// <summary>
    /// Пути к углам по NavMesh: куда идти агенту (ближайшее к позе место NavMesh), дойдёт ли он, не пробежит ли мимо игрока
    /// и не упрётся ли в дверь, которую не откроет (NavMesh проходит сквозь двери ЖК).
    /// </summary>
    public static class CornerPaths
    {
        // Ближайшее место NavMesh ищется в этом радиусе от позы угла, м.
        private const float SampleDistance = 1f;
        // Игрок на другом этаже (по высоте дальше этого, м) путь не загораживает.
        private const float SameFloorHeight = 1.5f;
        // На какой высоте над путём ищется дверь, м (как NpcDoorNavigator).
        private const float DoorCastHeight = 0.9f;

        private static readonly NavMeshPath s_Path = new();
        private static readonly RaycastHit[] s_Hits = new RaycastHit[16];

        /// <summary>Место NavMesh у позы угла - туда идёт агент, дальше монстр встаёт в позу.</summary>
        public static bool TryGetApproach(NavMeshAgent agent, INpcCorner corner, out Vector3 point)
        {
            point = corner != null && corner.Pose != null ? corner.Pose.position : Vector3.zero;

            if (corner == null || corner.Pose == null || agent == null)
            {
                return false;
            }

            if (!NavMesh.SamplePosition(point, out var hit, SampleDistance, agent.areaMask))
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

        /// <summary>
        /// Агент дойдёт до точки NavMesh целиком и не пробежит мимо игрока: путь нигде не подходит к игроку ближе PassRadius
        /// (уходить от игрока, стоя рядом с ним, можно) и не идёт сквозь дверь, которую бот не откроет. length - длина
        /// пути, м.
        /// </summary>
        public static bool TryGetSafePath(CornerQuery query, Vector3 target, out float length)
        {
            length = 0f;

            if (query.Agent == null || !query.Agent.isActiveAndEnabled || !query.Agent.isOnNavMesh)
            {
                return false;
            }

            if (!query.Agent.CalculatePath(target, s_Path) || s_Path.status != NavMeshPathStatus.PathComplete)
            {
                return false;
            }

            var corners = s_Path.corners;

            if (corners.Length == 0)
            {
                return false;
            }

            for (int i = 1; i < corners.Length; i++)
            {
                length += Vector3.Distance(corners[i - 1], corners[i]);

                if (query.Player == null)
                {
                    continue;
                }

                // Первый отрезок начинается там, где монстр стоит: если ближе всего к игроку его начало, монстр от игрока
                // уходит - так можно, даже если игрок рядом.
                float distance = DistanceToSegment(query.PlayerPosition, corners[i - 1], corners[i], out float along);

                if (distance < query.PassRadius && (i > 1 || along > 0.001f))
                {
                    return false;
                }
            }

            for (int i = 1; i < corners.Length; i++)
            {
                if (IsDoorBlocking(query, corners[i - 1], corners[i]))
                {
                    return false;
                }
            }

            return true;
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

        // Расстояние по горизонтали от точки до отрезка и где на нём ближайшая точка (0 - начало, 1 - конец); игрок на другом
        // этаже - бесконечность.
        private static float DistanceToSegment(Vector3 point, Vector3 a, Vector3 b, out float along)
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
