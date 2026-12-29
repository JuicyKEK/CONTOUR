using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.PoolManager
{
    /// <summary>
    /// Чаша бассейна для плавания PoolManager - без навигационной сетки.
    ///  - Где чаша: коробка Bowl Area (BoxCollider; берутся его размеры, физика не нужна), стороны - по осям мира.
    ///  - Где вода: мировой Y поверхности воды (Water Surface - её двигает ENV). Нет ссылки - вода на верху коробки.
    ///  - Где дно: луч вниз от воды до первого коллайдера окружения; нет попадания - низ коробки.
    ///  - Плавает внутри коробки с отступом Swim Wall Margin от стенок и там, где глубина не меньше Min Swim Depth; корень - на
    ///    Root Above Water выше воды, но не ниже дна.
    /// </summary>
    public sealed class PoolManagerBowl
    {
        private const float RayLength = 6f;
        private const int SwimmableSteps = 10;

        private static readonly RaycastHit[] s_Hits = new RaycastHit[8];

        private readonly PoolManagerSettingsSO m_Settings;
        private readonly BoxCollider m_Area;
        private readonly Transform m_Water;
        private readonly Transform m_ClimbOutPoint;
        private readonly Transform m_Self;

        public PoolManagerBowl(PoolManagerSettingsSO settings, BoxCollider area, Transform water, Transform climbOutPoint, Transform self)
        {
            m_Settings = settings;
            m_Area = area;
            m_Water = water;
            m_ClimbOutPoint = climbOutPoint;
            m_Self = self;
        }

        /// <summary>Чаша задана (есть коробка).</summary>
        public bool IsValid => m_Area != null;

        public Transform ClimbOutPoint => m_ClimbOutPoint;

        /// <summary>Границы чаши в мире (по коробке, без физики).</summary>
        public Bounds Bounds
        {
            get
            {
                if (m_Area == null)
                {
                    return new Bounds(m_Self.position, Vector3.zero);
                }

                var t = m_Area.transform;
                var half = m_Area.size * 0.5f;
                var bounds = new Bounds(t.TransformPoint(m_Area.center), Vector3.zero);

                for (int i = 0; i < 8; i++)
                {
                    var corner = new Vector3((i & 1) == 0 ? -half.x : half.x, (i & 2) == 0 ? -half.y : half.y, (i & 4) == 0 ? -half.z : half.z);
                    bounds.Encapsulate(t.TransformPoint(m_Area.center + corner));
                }

                return bounds;
            }
        }

        /// <summary>Высота борта (мир): Climb Out Point стоит на нём; нет точки - верх коробки чаши.</summary>
        public float DeckY => m_ClimbOutPoint != null ? m_ClimbOutPoint.position.y : Bounds.max.y;

        /// <summary>Высота поверхности воды (мир).</summary>
        public float WaterY => m_Water != null ? m_Water.position.y : Bounds.max.y;

        /// <summary>Точка по полу (XZ) внутри чаши, без отступа.</summary>
        public bool ContainsXZ(Vector3 point)
        {
            var b = Bounds;
            return point.x >= b.min.x && point.x <= b.max.x && point.z >= b.min.z && point.z <= b.max.z;
        }

        /// <summary>Игрок в воде: внутри чаши по полу, и поверхность воды выше его ног больше чем на depth.</summary>
        public bool IsInWaterDeeper(Vector3 feet, float depth)
        {
            return IsValid && ContainsXZ(feet) && feet.y < Bounds.max.y && WaterY - feet.y > depth;
        }

        /// <summary>Сколько метров по полу от точки до края чаши (внутри чаши - 0).</summary>
        public float DistanceToEdge(Vector3 point)
        {
            var b = Bounds;
            float dx = Mathf.Max(b.min.x - point.x, 0f, point.x - b.max.x);
            float dz = Mathf.Max(b.min.z - point.z, 0f, point.z - b.max.z);
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>Ближайшая к точке точка, где можно плыть (у края - с отступом; мелко - ближе к глубокому краю).</summary>
        public Vector3 SwimPointNear(Vector3 point)
        {
            return ToSwimmable(ClampToSwim(point));
        }

        /// <summary>Самое глубокое место для ожидания и подъёма: у Climb Out Point (западный край), с отступом от стенки.</summary>
        public Vector3 DeepEnd
        {
            get
            {
                var from = m_ClimbOutPoint != null ? m_ClimbOutPoint.position : Bounds.center;
                return ClampToSwim(from);
            }
        }

        /// <summary>Сюда можно плыть: внутри чаши с отступом и вода не мельче Min Swim Depth.</summary>
        public bool CanSwim(Vector3 point)
        {
            return Depth(point) >= m_Settings.MinSwimDepth;
        }

        /// <summary>Глубина воды над дном в этой точке (XZ), м.</summary>
        public float Depth(Vector3 point)
        {
            return WaterY - BottomY(point);
        }

        /// <summary>Высота корня в воде в этой точке: Root Above Water над водой, но не ниже дна.</summary>
        public float RootY(Vector3 point)
        {
            return Mathf.Max(WaterY + m_Settings.RootAboveWater, BottomY(point));
        }

        /// <summary>Дно под точкой (XZ): луч вниз от верха коробки чаши (вода, игрок и сам он - не дно); мимо - низ коробки.</summary>
        public float BottomY(Vector3 point)
        {
            var b = Bounds;
            var from = new Vector3(point.x, b.max.y, point.z);
            var physics = m_Self.gameObject.scene.GetPhysicsScene();
            int count = physics.Raycast(from, Vector3.down, s_Hits, RayLength, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float best = float.NegativeInfinity;

            for (int i = 0; i < count; i++)
            {
                var hit = s_Hits[i];

                if (hit.collider.transform.IsChildOf(m_Self) || m_Water != null && hit.collider.transform.IsChildOf(m_Water)
                    || hit.collider.attachedRigidbody != null && hit.collider.attachedRigidbody.isKinematic == false)
                {
                    continue;
                }

                // Игрок и его тело (CharacterController) - не дно.
                if (hit.collider is CharacterController)
                {
                    continue;
                }

                best = Mathf.Max(best, hit.point.y);
            }

            return float.IsNegativeInfinity(best) ? b.min.y : best;
        }

        /// <summary>Внутрь чаши с отступом от стенок (по полу).</summary>
        public Vector3 ClampToSwim(Vector3 point)
        {
            var b = Bounds;
            float m = m_Settings.SwimWallMargin;
            float minX = Mathf.Min(b.min.x + m, b.center.x), maxX = Mathf.Max(b.max.x - m, b.center.x);
            float minZ = Mathf.Min(b.min.z + m, b.center.z), maxZ = Mathf.Max(b.max.z - m, b.center.z);
            return new Vector3(Mathf.Clamp(point.x, minX, maxX), point.y, Mathf.Clamp(point.z, minZ, maxZ));
        }

        /// <summary>Случайная точка, где можно плыть; не нашлась - глубокий край.</summary>
        public Vector3 RandomSwimPoint()
        {
            var b = Bounds;

            for (int i = 0; i < 8; i++)
            {
                var candidate = ClampToSwim(new Vector3(Random.Range(b.min.x, b.max.x), 0f, Random.Range(b.min.z, b.max.z)));

                if (CanSwim(candidate))
                {
                    return candidate;
                }
            }

            return DeepEnd;
        }

        // Мелко - шагами к глубокому краю, пока не станет глубоко; нигде - глубокий край.
        private Vector3 ToSwimmable(Vector3 point)
        {
            if (CanSwim(point))
            {
                return point;
            }

            var deep = DeepEnd;

            for (int i = 1; i <= SwimmableSteps; i++)
            {
                var candidate = Vector3.Lerp(point, deep, i / (float)SwimmableSteps);

                if (CanSwim(candidate))
                {
                    return candidate;
                }
            }

            return deep;
        }
    }
}
