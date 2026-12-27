using Game.Scripts.InteractionObjects.Interfaces;
using UnityEngine;

namespace Game.Scripts.NPC.Runtime.Core
{
    /// <summary>
    /// Живой (не заранее расставленный, в отличие от NpcPatrolPoint.DoorToPass)
    /// поиск двери прямо по курсу движения бота - нужен состояниям вроде Chase,
    /// где маршрут динамический (за игроком) и заранее привязать дверь нельзя.
    /// </summary>
    public static class NpcDoorNavigator
    {
        // Дверь ищется до поворота пути и чуть дальше; но не ближе этого, чтобы дверь сразу за поворотом не терялась.
        private const float MinCastDistance = 0.6f;
        private const float CornerMargin = 0.3f;

        private const float CastHeight = 0.9f;
        private const float MinApproachCos = 0.2f;

        private static readonly RaycastHit[] s_Hits = new RaycastHit[16];
        private static readonly Vector3[] s_Corners = new Vector3[32];

        /// <summary>
        /// Ищет ЗАКРЫТУЮ дверь (IInteractionDoor) впереди бота по его пути: к следующему повороту пути агента и
        /// не дальше этого поворота (дверь за поворотом, куда путь не ведёт, - не на пути). Пути нет - по
        /// desiredVelocity агента, а если он стоит - по forward. Открытые двери не мешают и не возвращаются.
        /// </summary>
        public static IInteractionDoor DetectDoorAhead(NpcBlackboard blackboard)
        {
            var definition = blackboard.Definition;
            var agent = blackboard.Agent;

            if (agent == null)
            {
                return null;
            }

            Vector3 origin = blackboard.Self.position + Vector3.up * 0.9f;
            Vector3 direction;
            float distance = definition.DoorDetectionDistance;

            if (TryGetPathDirection(agent, blackboard.Self, out var toCorner, out float cornerDistance))
            {
                direction = toCorner;
                distance = Mathf.Min(distance, Mathf.Max(MinCastDistance, cornerDistance + CornerMargin));
            }
            else
            {
                Vector3 desired = agent.isActiveAndEnabled ? agent.desiredVelocity : Vector3.zero;
                desired.y = 0f;
                direction = desired.sqrMagnitude > 0.01f ? desired.normalized : blackboard.Self.forward;
            }

            int mask = definition.DoorDetectionMask.value != 0 ? definition.DoorDetectionMask.value : Physics.AllLayers;

            int count = Physics.SphereCastNonAlloc(
                origin,
                definition.DoorDetectionRadius,
                direction,
                s_Hits,
                distance,
                mask,
                QueryTriggerInteraction.Collide);

            IInteractionDoor nearestDoor = null;
            float nearestDistance = float.MaxValue;

            for (int i = 0; i < count; i++)
            {
                var hit = s_Hits[i];

                if (hit.collider == null || hit.collider.transform.IsChildOf(blackboard.Self))
                {
                    continue;
                }

                var door = hit.collider.GetComponentInParent<IInteractionDoor>();

                if (door == null || door.IsOpen.CurrentValue)
                {
                    continue;
                }

                // Дистанция 0 - каст начался внутри коллайдера (бот уже в проёме): такая дверь не впереди.
                if (hit.distance <= 0f || hit.distance >= nearestDistance)
                {
                    continue;
                }

                nearestDistance = hit.distance;
                nearestDoor = door;
            }

            return nearestDoor;
        }

        /// <summary>
        /// Дверь, которую бот не откроет (запертая; если открывать не умеет - любая закрытая), на пути агента не
        /// дальше maxDistance по пути. Сфера идёт по отрезкам пути; дверь на пути, только если путь пересекает её
        /// полотно (дверь сбоку от пути - не на пути). Бот уже в коллайдере двери (сфера стартует внутри) - дверь
        /// всё равно впереди, пока его центр по эту сторону плоскости полотна. Пути нет - по desiredVelocity, а если
        /// бот стоит - по forward.
        /// faceNormal - нормаль полотна к боту (по полу); stopDistance - сколько ещё пройти по пути, чтобы центр бота
        /// встал в stopGap от ближней грани полотна (меньше нуля - бот уже ближе).
        /// </summary>
        public static bool TryFindBlockingDoorOnPath(NpcBlackboard blackboard, float maxDistance, float stopGap,
            out IInteractionDoor door, out Vector3 faceNormal, out float stopDistance)
        {
            door = null;
            faceNormal = default;
            stopDistance = float.MaxValue;
            var agent = blackboard.Agent;

            if (agent == null)
            {
                return false;
            }

            Transform self = blackboard.Self;
            Vector3 from = self.position;
            int cornerCount = agent.isActiveAndEnabled && agent.isOnNavMesh && agent.hasPath ? agent.path.GetCornersNonAlloc(s_Corners) : 0;

            if (cornerCount == 0)
            {
                Vector3 desired = agent.isActiveAndEnabled ? agent.desiredVelocity : Vector3.zero;
                desired.y = 0f;
                Vector3 forward = self.forward;
                forward.y = 0f;
                Vector3 direction = desired.sqrMagnitude > 0.01f ? desired.normalized : forward.normalized;
                Vector3 to = from + direction * (maxDistance + blackboard.Definition.DoorDetectionRadius + 0.2f);
                return CastPathSegment(blackboard, from, to, 0f, maxDistance, stopGap, ref door, ref faceNormal, ref stopDistance);
            }

            float travelled = 0f;

            for (int i = 0; i < cornerCount && travelled < maxDistance; i++)
            {
                Vector3 corner = s_Corners[i];
                Vector3 step = corner - from;
                step.y = 0f;
                float length = step.magnitude;

                // Угол под ботом (или вплотную к предыдущему) - отрезка нет.
                if (length < 0.1f)
                {
                    continue;
                }

                CastPathSegment(blackboard, from, corner, travelled, maxDistance - travelled, stopGap, ref door, ref faceNormal, ref stopDistance);

                if (door != null)
                {
                    return true;
                }

                travelled += length;
                from = corner;
            }

            return door != null;
        }

        /// <summary>
        /// Между точками стоит дверь, которую бот не откроет (запертая; если открывать не умеет - любая закрытая).
        /// </summary>
        public static bool IsBlockedByDoor(NpcBlackboard blackboard, Vector3 from, Vector3 to)
        {
            IInteractionDoor door = null;
            Vector3 faceNormal = default;
            float stopDistance = float.MaxValue;
            return CastPathSegment(blackboard, from, to, 0f, float.MaxValue, 0f, ref door, ref faceNormal, ref stopDistance);
        }

        private static bool CastPathSegment(NpcBlackboard blackboard, Vector3 from, Vector3 to, float travelled, float castDistance,
            float stopGap, ref IInteractionDoor door, ref Vector3 faceNormal, ref float stopDistance)
        {
            var definition = blackboard.Definition;
            Vector3 step = to - from;
            step.y = 0f;
            float length = step.magnitude;

            if (length < 0.01f)
            {
                return false;
            }

            Vector3 direction = step / length;
            int mask = definition.DoorDetectionMask.value != 0 ? definition.DoorDetectionMask.value : Physics.AllLayers;
            int count = Physics.SphereCastNonAlloc(
                from + Vector3.up * CastHeight,
                definition.DoorDetectionRadius,
                direction,
                s_Hits,
                Mathf.Min(length, castDistance),
                mask,
                QueryTriggerInteraction.Collide);

            for (int i = 0; i < count; i++)
            {
                var hit = s_Hits[i];

                if (hit.collider == null || hit.collider.transform.IsChildOf(blackboard.Self))
                {
                    continue;
                }

                var candidate = hit.collider.GetComponentInParent<IInteractionDoor>();

                if (candidate == null || candidate.IsOpen.CurrentValue || (!candidate.IsLocked.CurrentValue && definition.CanOpenDoors))
                {
                    continue;
                }

                // Плоскость полотна - по коллайдеру самой двери (удар мог прийти в засов или ручку).
                var panelCollider = (candidate as Component)?.GetComponent<Collider>();

                if (!TryGetPanel(panelCollider != null && panelCollider.enabled ? panelCollider : hit.collider, from,
                        out Vector3 centre, out Vector3 normal, out Vector3 along, out float halfThickness, out float halfWidth))
                {
                    continue;
                }

                // Путь проходит сквозь полотно: начало отрезка по эту сторону плоскости, конец - по ту, в ширину двери.
                Vector3 fromCentre = from - centre;
                Vector3 toCentre = to - centre;
                fromCentre.y = 0f;
                toCentre.y = 0f;
                float startSide = Vector3.Dot(fromCentre, normal);
                float endSide = Vector3.Dot(toCentre, normal);

                if (startSide < 0f || endSide >= 0f)
                {
                    continue;
                }

                Vector3 crossing = fromCentre + (toCentre - fromCentre) * (startSide / (startSide - endSide));

                if (Mathf.Abs(Vector3.Dot(crossing, along)) > halfWidth + definition.DoorDetectionRadius)
                {
                    continue;
                }

                float approachCos = Mathf.Max(MinApproachCos, -Vector3.Dot(direction, normal));
                float distance = travelled + (startSide - halfThickness - stopGap) / approachCos;

                if (distance < stopDistance)
                {
                    stopDistance = distance;
                    door = candidate;
                    faceNormal = normal;
                }
            }

            return door != null;
        }

        /// <summary>
        /// Полотно двери по её коллайдеру: центр, нормаль к точке towards и направление вдоль полотна (по полу),
        /// половина толщины и половина ширины. Толщина - самая тонкая из горизонтальных осей коробки.
        /// </summary>
        private static bool TryGetPanel(Collider collider, Vector3 towards, out Vector3 centre, out Vector3 normal, out Vector3 along,
            out float halfThickness, out float halfWidth)
        {
            centre = collider.bounds.center;
            normal = Vector3.forward;
            along = Vector3.right;
            halfThickness = collider.bounds.extents.z;
            halfWidth = collider.bounds.extents.x;

            if (collider is BoxCollider box)
            {
                Transform t = box.transform;
                Vector3 scale = t.lossyScale;
                Vector3 size = new Vector3(Mathf.Abs(box.size.x * scale.x), Mathf.Abs(box.size.y * scale.y), Mathf.Abs(box.size.z * scale.z));
                float upX = Mathf.Abs(t.right.y);
                float upY = Mathf.Abs(t.up.y);
                float upZ = Mathf.Abs(t.forward.y);
                Vector3 axisA;
                Vector3 axisB;
                float sizeA;
                float sizeB;

                // Две горизонтальные оси коробки: вертикальная та, что ближе всех к "вверх".
                if (upY >= upX && upY >= upZ)
                {
                    axisA = t.right;
                    sizeA = size.x;
                    axisB = t.forward;
                    sizeB = size.z;
                }
                else if (upZ >= upX)
                {
                    axisA = t.right;
                    sizeA = size.x;
                    axisB = t.up;
                    sizeB = size.y;
                }
                else
                {
                    axisA = t.up;
                    sizeA = size.y;
                    axisB = t.forward;
                    sizeB = size.z;
                }

                bool thinA = sizeA <= sizeB;
                centre = t.TransformPoint(box.center);
                normal = thinA ? axisA : axisB;
                along = thinA ? axisB : axisA;
                halfThickness = (thinA ? sizeA : sizeB) * 0.5f;
                halfWidth = (thinA ? sizeB : sizeA) * 0.5f;
            }
            else if (halfWidth < halfThickness)
            {
                normal = Vector3.right;
                along = Vector3.forward;
                (halfThickness, halfWidth) = (halfWidth, halfThickness);
            }

            normal.y = 0f;
            along.y = 0f;

            if (normal.sqrMagnitude < 0.0001f || along.sqrMagnitude < 0.0001f)
            {
                return false;
            }

            normal.Normalize();
            along.Normalize();
            Vector3 toTarget = towards - centre;
            toTarget.y = 0f;

            if (Vector3.Dot(toTarget, normal) < 0f)
            {
                normal = -normal;
            }

            return true;
        }

        /// <summary>
        /// Направление и расстояние до следующего поворота пути агента. Так "впереди" - туда, куда ведёт путь, а не
        /// куда бот смотрит или куда проскочит прямой луч: иначе бот у поворота (или закончивший поиск лицом к запертой
        /// двери) считал бы своей дверь за поворотом и бился в неё, хотя путь идёт мимо.
        /// </summary>
        private static bool TryGetPathDirection(UnityEngine.AI.NavMeshAgent agent, Transform self, out Vector3 direction, out float distance)
        {
            direction = default;
            distance = 0f;

            if (!agent.isActiveAndEnabled || !agent.isOnNavMesh || !agent.hasPath)
            {
                return false;
            }

            // The first corner of the path that is not right under the bot (standing on a corner, the next one counts).
            foreach (var corner in agent.path.corners)
            {
                Vector3 toCorner = corner - self.position;
                toCorner.y = 0f;
                distance = toCorner.magnitude;

                if (distance >= 0.1f)
                {
                    direction = toCorner / distance;
                    return true;
                }
            }

            return false;
        }
    }
}
