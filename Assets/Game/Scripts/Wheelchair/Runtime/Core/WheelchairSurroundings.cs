using System;
using AZE.AdvancedFirstPerson;
using Game.Scripts.InteractionObjects.Interfaces;
using UnityEngine;

namespace Game.Scripts.Wheelchair.Core
{
    /// <summary>
    /// Что вокруг кресла-каталки: помещается ли оно вместе с игроком за ручками, куда их вытолкнуть из стены и где под ними
    /// пол. Само кресло, игрок и триггеры не считаются.
    /// </summary>
    public sealed class WheelchairSurroundings : IDisposable
    {
        private const int IgnoreRaycastLayer = 2;
        private const int MaxPushOutPasses = 4;
        // Касание мельче этого (м) - не препятствие.
        private const float MinPenetration = 0.0005f;
        // Не вышло вытолкнуть совсем, но осталось не больше этого (м) - помещается.
        private const float MaxPenetration = 0.002f;
        // Выталкивает почти вверх или вниз - это пол, порожек или то, под чем кресло проезжает.
        private const float MinFlatness = 0.7f;
        // Ниже этого (м) тело игрока не проверяется: там пол и мусор, через которые он перешагивает.
        private const float BodyBottom = 0.1f;
        // Свободное место ищется телом чуть уже настоящего (м): стена, к которой игрок прижат, не мешает.
        private const float BodyGap = 0.02f;
        // Пол ищется от стольких метров над креслом до стольких же под ним.
        private const float FloorProbe = 0.3f;

        // Коллайдер и его место в осях кресла.
        private readonly struct Part
        {
            public readonly Collider Collider;
            public readonly Vector3 Position;
            public readonly Quaternion Rotation;

            public Part(Collider collider, Vector3 position, Quaternion rotation)
            {
                Collider = collider;
                Position = position;
                Rotation = rotation;
            }
        }

        private readonly Transform m_Chair;
        private readonly Transform m_Player;
        private readonly LayerMask m_Mask;
        private readonly CapsuleCollider m_Body;
        private readonly Part[] m_Parts;
        private readonly Collider[] m_Overlaps = new Collider[32];
        private readonly RaycastHit[] m_Hits = new RaycastHit[16];

        /// <param name="boxes">Коробки кресла.</param>
        /// <param name="player">Тело игрока: такая же капсула ставится за ручками.</param>
        /// <param name="standPoint">Где игрок стоит, пока катит, в осях кресла.</param>
        public WheelchairSurroundings(Transform chair, BoxCollider[] boxes, PlayerMovementStateMachine player, Vector3 standPoint,
            LayerMask mask)
        {
            m_Chair = chair;
            m_Player = player.transform;
            m_Mask = mask;
            m_Body = CreateBody(chair, player);
            m_Parts = new Part[boxes.Length + 1];
            var toChair = Quaternion.Inverse(chair.rotation);

            for (int i = 0; i < boxes.Length; i++)
            {
                var box = boxes[i].transform;
                m_Parts[i] = new Part(boxes[i], toChair * (box.position - chair.position), toChair * box.rotation);
            }

            m_Parts[boxes.Length] = new Part(m_Body, standPoint, Quaternion.identity);
        }

        /// <summary>
        /// Игрок помещается, стоя на полу в точке point.
        /// </summary>
        public bool IsBodyFree(Vector3 point)
        {
            GetCapsule(point, out var bottom, out var top);
            int count = Physics.OverlapCapsuleNonAlloc(bottom, top, m_Body.radius - BodyGap, m_Overlaps, m_Mask,
                QueryTriggerInteraction.Ignore);

            for (int i = 0; i < count; i++)
            {
                if (!IsOwn(m_Overlaps[i].transform))
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// Сколько метров (не больше distance) игрок может отойти из точки point в сторону direction.
        /// </summary>
        public float GetFreeDistance(Vector3 point, Vector3 direction, float distance)
        {
            GetCapsule(point, out var bottom, out var top);
            int count = Physics.CapsuleCastNonAlloc(bottom, top, m_Body.radius - BodyGap, direction, m_Hits, distance, m_Mask,
                QueryTriggerInteraction.Ignore);

            for (int i = 0; i < count; i++)
            {
                // Расстояние 0 - касался этого ещё в начале.
                if (m_Hits[i].distance > 0f && !IsOwn(m_Hits[i].transform))
                {
                    distance = Mathf.Min(distance, m_Hits[i].distance);
                }
            }

            return distance;
        }

        /// <summary>
        /// Сдвигает кресло по горизонтали так, чтобы ни оно, ни игрок за ручками ни во что не входили. False - не
        /// помещается.
        /// </summary>
        public bool TryPushOut(ref Vector3 position, Quaternion rotation)
        {
            for (int pass = 0; pass < MaxPushOutPasses; pass++)
            {
                if (!PushOutOnce(ref position, rotation, MinPenetration))
                {
                    return true;
                }
            }

            var checkedPosition = position;
            return !PushOutOnce(ref checkedPosition, rotation, MaxPenetration);
        }

        /// <summary>
        /// Закрытая незапертая дверь, створка которой проходит сквозь само кресло: её закрыли, когда оно стояло в проёме.
        /// Створка, которой кресло только касается, не считается.
        /// </summary>
        public bool TryFindShutDoor(out IInteractionDoor door)
        {
            foreach (var part in m_Parts)
            {
                if (part.Collider == m_Body)
                {
                    continue;
                }

                var position = m_Chair.position + m_Chair.rotation * part.Position;
                var rotation = m_Chair.rotation * part.Rotation;
                int count = FindOverlaps(part.Collider, position, rotation);

                for (int i = 0; i < count; i++)
                {
                    var other = m_Overlaps[i];
                    door = other.GetComponentInParent<IInteractionDoor>();

                    if (door != null && !door.IsOpen.CurrentValue && !door.IsLocked.CurrentValue &&
                        Physics.ComputePenetration(part.Collider, position, rotation, other, other.transform.position,
                            other.transform.rotation, out _, out float depth) && depth > MaxPenetration)
                    {
                        return true;
                    }
                }
            }

            door = null;
            return false;
        }

        /// <summary>
        /// Высота пола под точкой (не дальше FloorProbe от её высоты).
        /// </summary>
        public bool TryFindFloor(Vector3 point, out float height)
        {
            int count = Physics.RaycastNonAlloc(point + Vector3.up * FloorProbe, Vector3.down, m_Hits, FloorProbe * 2f, m_Mask,
                QueryTriggerInteraction.Ignore);
            height = float.MinValue;

            for (int i = 0; i < count; i++)
            {
                if (!IsOwn(m_Hits[i].transform))
                {
                    height = Mathf.Max(height, m_Hits[i].point.y);
                }
            }

            return height > float.MinValue;
        }

        public void Dispose()
        {
            if (m_Body != null)
            {
                UnityEngine.Object.Destroy(m_Body.gameObject);
            }
        }

        // True - пришлось сдвинуть: вошли глубже tolerance.
        private bool PushOutOnce(ref Vector3 position, Quaternion rotation, float tolerance)
        {
            bool isMoved = false;

            foreach (var part in m_Parts)
            {
                var partRotation = rotation * part.Rotation;
                var partPosition = position + rotation * part.Position;
                int count = FindOverlaps(part.Collider, partPosition, partRotation);

                for (int i = 0; i < count; i++)
                {
                    var other = m_Overlaps[i];
                    var otherTransform = other.transform;

                    if (IsOwn(otherTransform) || !Physics.ComputePenetration(part.Collider, partPosition, partRotation, other,
                            otherTransform.position, otherTransform.rotation, out var direction, out float depth) || depth < tolerance)
                    {
                        continue;
                    }

                    direction.y = 0f;
                    float flatness = direction.magnitude;

                    if (flatness < MinFlatness)
                    {
                        continue;
                    }

                    // Чтобы выйти на depth вдоль наклонного направления, по горизонтали нужно пройти больше.
                    var push = direction * (depth / (flatness * flatness));
                    position += push;
                    partPosition += push;
                    isMoved = true;
                }
            }

            return isMoved;
        }

        private int FindOverlaps(Collider part, Vector3 position, Quaternion rotation)
        {
            if (part is BoxCollider box)
            {
                var scale = box.transform.lossyScale;
                return Physics.OverlapBoxNonAlloc(position + rotation * Vector3.Scale(box.center, scale),
                    Vector3.Scale(box.size, scale) * 0.5f, m_Overlaps, rotation, m_Mask, QueryTriggerInteraction.Ignore);
            }

            GetCapsule(position, out var bottom, out var top);
            return Physics.OverlapCapsuleNonAlloc(bottom, top, m_Body.radius, m_Overlaps, m_Mask, QueryTriggerInteraction.Ignore);
        }

        // Центры нижнего и верхнего шаров тела, которое стоит в точке point.
        private void GetCapsule(Vector3 point, out Vector3 bottom, out Vector3 top)
        {
            float half = m_Body.height * 0.5f - m_Body.radius;
            var center = point + m_Body.center;
            bottom = center + Vector3.down * half;
            top = center + Vector3.up * half;
        }

        private bool IsOwn(Transform target)
        {
            return target.IsChildOf(m_Chair) || target.IsChildOf(m_Player);
        }

        /// <summary>
        /// Тело игрока для расчёта выталкивания: капсула с его ростом стоя и радиусом вместе с зазором, на котором
        /// CharacterController держится от стен. Триггер на слое Ignore Raycast - никому не мешает.
        /// </summary>
        private static CapsuleCollider CreateBody(Transform chair, PlayerMovementStateMachine player)
        {
            var holder = new GameObject("WheelchairPlayerBody") { layer = IgnoreRaycastLayer };
            holder.transform.SetParent(chair, false);
            var body = holder.AddComponent<CapsuleCollider>();
            float height = player.GetStandingHeight();
            body.isTrigger = true;
            body.radius = player.Controller.radius + player.Controller.skinWidth;
            body.height = height - BodyBottom;
            body.center = Vector3.up * ((height + BodyBottom) * 0.5f);
            return body;
        }
    }
}
