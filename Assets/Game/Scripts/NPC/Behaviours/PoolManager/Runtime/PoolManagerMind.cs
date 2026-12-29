using System.Collections.Generic;
using Game.Scripts.InteractionObjects.Interfaces;
using Game.Scripts.NPC.Runtime.Controllers;
using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.PoolManager
{
    /// <summary>Где PoolManager сейчас: в воде, на суше или мёртв.</summary>
    public enum PoolManagerPhase
    {
        Water,
        Land,
        Dead
    }

    /// <summary>
    /// Общее для состояний PoolManager: где он (вода, суша, мёртв), его чувства, тело, сюжет, чаша и места локации (точки суши,
    /// выходы из чаши, сауна и точка у её двери).
    /// </summary>
    public sealed class PoolManagerMind
    {
        private static readonly Collider[] s_Overlaps = new Collider[32];
        private static readonly Collider[] s_Doors = new Collider[16];

        private readonly List<Transform> m_LandPoints = new();
        private readonly List<Transform> m_BowlExits = new();
        private float m_HeardAt = -100f;
        private float m_ListenedAt = -100f;

        public PoolManagerMind(PoolManagerSettingsSO settings, PoolManagerSenses senses, PoolManagerBody body, PoolManagerStory story,
            PoolManagerBowl bowl, PoolManagerSwim swim, BoxCollider saunaArea, Transform saunaDoorPoint, IEnumerable<Transform> landPoints,
            IEnumerable<Transform> bowlExits, Transform self)
        {
            Settings = settings;
            Senses = senses;
            Body = body;
            Story = story;
            Bowl = bowl;
            Swim = swim;
            SaunaArea = saunaArea;
            SaunaDoorPoint = saunaDoorPoint;
            Self = self;
            Add(m_LandPoints, landPoints);
            Add(m_BowlExits, bowlExits);
        }

        public PoolManagerSettingsSO Settings { get; }
        public PoolManagerSenses Senses { get; }
        public PoolManagerBody Body { get; }
        public PoolManagerStory Story { get; }
        public PoolManagerBowl Bowl { get; }
        public PoolManagerSwim Swim { get; }
        public BoxCollider SaunaArea { get; }
        public Transform SaunaDoorPoint { get; }
        public Transform Self { get; }
        public IReadOnlyList<Transform> LandPoints => m_LandPoints;
        public IReadOnlyList<Transform> BowlExits => m_BowlExits;

        public PoolManagerPhase Phase { get; set; } = PoolManagerPhase.Water;

        /// <summary>Сколько секунд он уже сохнет (заперт, печь включена); сбрасывается, когда это кончилось.</summary>
        public float DryTime { get; set; }

        /// <summary>Дверь сауны (её полотно перед Sauna Door Point). Пусто - ищется сама (TryFindSaunaDoor).</summary>
        public IInteractionDoor SaunaDoor { get; set; }

        /// <summary>Внутри сауны: корень в коробке сауны и не в проёме двери (дверь за ним закрывается).</summary>
        public bool IsInSauna => PoolManagerBox.Contains(SaunaArea, Self.position + Vector3.up * 0.5f) && !IsInDoorway(Self.position);

        /// <summary>Заперт в сауне: он внутри и засов закрыт.</summary>
        public bool IsTrapped => Phase == PoolManagerPhase.Land && IsInSauna && Story.IsBolted;

        /// <summary>Слышал игрока не раньше Bang After Sound Seconds назад.</summary>
        public bool HeardRecently => Senses.Now - m_HeardAt <= Settings.BangAfterSoundSeconds;

        public void MarkHeard()
        {
            m_HeardAt = Senses.Now;
        }

        /// <summary>Listen можно играть: с прошлого прошло не меньше Listen Cooldown.</summary>
        public bool CanListen => Senses.Now - m_ListenedAt >= Settings.ListenCooldown;

        public void MarkListened()
        {
            m_ListenedAt = Senses.Now;
        }

        /// <summary>
        /// Точка в проёме двери сауны: ближе Doorway Half Depth к плоскости полотна (в обе стороны) и не дальше Doorway Half Width
        /// вбок от оси двери. Полотно - Door Leaf Distance перед Sauna Door Point.
        /// </summary>
        public bool IsInDoorway(Vector3 point)
        {
            if (SaunaDoorPoint == null)
            {
                return false;
            }

            var forward = SaunaDoorPoint.forward;
            forward.y = 0f;

            if (forward.sqrMagnitude < 1e-6f)
            {
                return false;
            }

            forward.Normalize();
            var offset = point - (SaunaDoorPoint.position + forward * Settings.DoorLeafDistance);
            offset.y = 0f;
            float depth = Vector3.Dot(offset, forward);
            float side = Vector3.Dot(offset, Vector3.Cross(Vector3.up, forward));
            return Mathf.Abs(depth) < Settings.DoorwayHalfDepth && Mathf.Abs(side) < Settings.DoorwayHalfWidth;
        }

        /// <summary>
        /// Стоит в проёме двери сауны, а дверь закрыли (или закрывают): сразу распахивает её обратно - створка не проходит сквозь
        /// него, засов на открытую дверь не задвигается. Запертую не трогает. true - распахнул.
        /// </summary>
        public bool KeepDoorwayOpen(DoorOpenerKind opener, LayerMask doors)
        {
            if (Phase != PoolManagerPhase.Land || !IsInDoorway(Self.position))
            {
                return false;
            }

            var door = SaunaDoor ?? TryFindSaunaDoor(doors);

            if (door == null || door.IsOpen.CurrentValue || door.IsLocked.CurrentValue)
            {
                return false;
            }

            return door.TryOpenBy(opener) && door.IsOpen.CurrentValue;
        }

        /// <summary>Дверь сауны: у проёма (NpcDoorway) возле полотна, иначе - коллайдер слоя дверей на месте закрытого полотна.</summary>
        public IInteractionDoor TryFindSaunaDoor(LayerMask doors)
        {
            if (SaunaDoorPoint == null)
            {
                return null;
            }

            var forward = SaunaDoorPoint.forward;
            forward.y = 0f;
            forward.Normalize();
            var leaf = SaunaDoorPoint.position + forward * Settings.DoorLeafDistance;
            var doorways = NpcDoorway.All;

            for (int i = 0; i < doorways.Count; i++)
            {
                var doorway = doorways[i];
                var offset = doorway.Centre - leaf;
                offset.y = 0f;

                if (doorway.gameObject.scene == Self.gameObject.scene && offset.magnitude < 1f
                    && doorway.GetComponentInChildren<IInteractionDoor>(true) is { } found)
                {
                    SaunaDoor = found;
                    return found;
                }
            }

            if (doors.value != 0)
            {
                var physics = Self.gameObject.scene.GetPhysicsScene();
                int count = physics.OverlapBox(leaf + Vector3.up, new Vector3(0.6f, 0.5f, 0.6f), s_Doors, Quaternion.identity, doors,
                    QueryTriggerInteraction.Collide);

                for (int i = 0; i < count; i++)
                {
                    if (!s_Doors[i].transform.IsChildOf(Self) && s_Doors[i].GetComponentInParent<IInteractionDoor>() is { } found)
                    {
                        SaunaDoor = found;
                        return found;
                    }
                }
            }

            return null;
        }

        /// <summary>Игрок в пустой чаше (по полу внутри неё и ниже борта на полметра).</summary>
        public bool IsPlayerInBowl(Transform player)
        {
            return player != null && Bowl.IsValid && Bowl.ContainsXZ(player.position) && player.position.y < Bowl.Bounds.max.y - 0.5f;
        }

        /// <summary>Точка рядом с выходом из чаши (ближе Exit Clearance).</summary>
        public bool IsNearExit(Vector3 point)
        {
            foreach (var exit in m_BowlExits)
            {
                if (exit == null)
                {
                    continue;
                }

                var offset = exit.position - point;
                offset.y = 0f;

                if (offset.sqrMagnitude < Settings.ExitClearance * Settings.ExitClearance)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Следующая точка суши: случайная, не та же (если точек больше одной); игрок в пустой чаше - не у выходов из неё;
        /// засов закрыт, а он снаружи - не в сауне (не стоит у запертой двери). null - подходящих нет.
        /// </summary>
        public Transform PickRoamPoint(Transform current, bool playerInBowl)
        {
            int count = m_LandPoints.Count;

            if (count == 0)
            {
                return null;
            }

            int start = Random.Range(0, count);

            for (int i = 0; i < count; i++)
            {
                var point = m_LandPoints[(start + i) % count];

                if (point == current && count > 1 || playerInBowl && IsNearExit(point.position) || IsBehindBolt(point.position))
                {
                    continue;
                }

                return point;
            }

            return null;
        }

        /// <summary>Точка в сауне, а засов закрыт и он снаружи: туда ему не пройти.</summary>
        public bool IsBehindBolt(Vector3 point)
        {
            return SaunaArea != null && Story.IsBolted && !IsInSauna && PoolManagerBox.Contains(SaunaArea, point + Vector3.up * 0.5f);
        }

        /// <summary>
        /// Через дверь сауны (1,3 м, впритык) - строго по оси проёма: from и to по разные стороны двери - в way добавляются точка
        /// перед полотном и точка за ним (Door Clearance от полотна, полотно - Door Leaf Distance перед Sauna Door Point).
        /// </summary>
        public void AddSaunaDoorWay(Vector3 from, Vector3 to, List<Vector3> way)
        {
            if (SaunaArea == null || SaunaDoorPoint == null)
            {
                return;
            }

            bool isFromInside = PoolManagerBox.Contains(SaunaArea, from + Vector3.up * 0.5f);
            bool isToInside = PoolManagerBox.Contains(SaunaArea, to + Vector3.up * 0.5f);

            if (isFromInside == isToInside)
            {
                return;
            }

            var forward = SaunaDoorPoint.forward;
            forward.y = 0f;
            forward.Normalize();
            var leaf = SaunaDoorPoint.position + forward * Settings.DoorLeafDistance;
            var inside = leaf - forward * Settings.DoorClearance;
            var outside = leaf + forward * Settings.DoorClearance;

            // Уже в проёме - сразу к точке за полотном, без шага назад.
            if (!IsInDoorway(from))
            {
                way.Add(isFromInside ? inside : outside);
            }

            way.Add(isFromInside ? outside : inside);
        }

        /// <summary>
        /// Точка, где он будет стоять (ждёт, шарит рукой), не ближе Door Clearance к дверям (коллайдеры слоя doors): ближе -
        /// отодвигается от ближайшей точки двери по полу.
        /// </summary>
        public Vector3 AwayFromDoors(Vector3 point, LayerMask doors)
        {
            float clearance = Settings.DoorClearance;

            if (clearance <= 0f || doors.value == 0)
            {
                return point;
            }

            var physics = Self.gameObject.scene.GetPhysicsScene();

            for (int pass = 0; pass < 2; pass++)
            {
                int count = physics.OverlapSphere(point + Vector3.up * 0.5f, clearance, s_Doors, doors, QueryTriggerInteraction.Collide);
                bool isMoved = false;

                for (int i = 0; i < count; i++)
                {
                    var door = s_Doors[i];

                    if (door.transform.IsChildOf(Self))
                    {
                        continue;
                    }

                    var closest = door.ClosestPoint(point + Vector3.up * 0.5f);
                    var away = point - closest;
                    away.y = 0f;

                    if (away.magnitude >= clearance)
                    {
                        continue;
                    }

                    if (away.sqrMagnitude < 0.0001f)
                    {
                        away = point - door.bounds.center;
                        away.y = 0f;
                    }

                    if (away.sqrMagnitude < 0.0001f)
                    {
                        continue;
                    }

                    var moved = closest + away.normalized * clearance;
                    point = new Vector3(moved.x, point.y, moved.z);
                    isMoved = true;
                }

                if (!isMoved)
                {
                    break;
                }
            }

            return point;
        }

        /// <summary>
        /// Где лечь телу (Dry_Collapse): корень там, где стоит, или отступив назад (Corpse Back Step, до Corpse Back Steps раз),
        /// пока коробка трупа (Corpse Center, Corpse Size) не задевает ничего твёрдого. Сам он, игрок, триггеры и подвижные
        /// предметы не в счёт. Нигде не свободно - где стоит (isFree = false).
        /// </summary>
        public Vector3 FindCorpsePlace(Transform player, out bool isFree)
        {
            var rotation = Quaternion.Euler(0f, Self.eulerAngles.y, 0f);
            var back = rotation * Vector3.back;
            var half = Settings.CorpseSize * 0.5f;
            var physics = Self.gameObject.scene.GetPhysicsScene();

            for (int i = 0; i <= Settings.CorpseBackSteps; i++)
            {
                var root = Self.position + back * (Settings.CorpseBackStep * i);
                int count = physics.OverlapBox(root + rotation * Settings.CorpseCenter, half, s_Overlaps, rotation,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                bool isBlocked = false;

                for (int j = 0; j < count && !isBlocked; j++)
                {
                    var hit = s_Overlaps[j];
                    bool isIgnored = hit.transform.IsChildOf(Self) || player != null && hit.transform.IsChildOf(player)
                                     || hit is CharacterController || hit.attachedRigidbody != null && !hit.attachedRigidbody.isKinematic;
                    isBlocked = !isIgnored;
                }

                if (!isBlocked)
                {
                    isFree = true;
                    return root;
                }
            }

            isFree = false;
            return Self.position;
        }

        private static void Add(List<Transform> list, IEnumerable<Transform> items)
        {
            if (items == null)
            {
                return;
            }

            foreach (var item in items)
            {
                if (item != null)
                {
                    list.Add(item);
                }
            }
        }
    }
}
