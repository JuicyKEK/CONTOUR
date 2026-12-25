using System.Collections.Generic;
using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.Fearful
{
    /// <summary>
    /// Лужа крови под разорванными двойняшками: плоский меш (BloodPuddle проекта) на настоящем полу под ними. Пол ищется лучом
    /// вниз (своё тело, игрок и триггеры не в счёт), лужа ложится по его нормали чуть выше него (не мерцает с ним). Сколько
    /// лужа может расти - мерится один раз на месте: лучи по кругу вдоль пола (стена ближе - лужа меньше) и вниз у края (там
    /// нет пола на той же высоте - край, ступенька, щель - лужа меньше); лежащий на полу ключ лужа не накрывает - край не ближе
    /// Key Gap к нему. Места меньше Min Radius - лужи нет. Коллайдера у лужи нет: луч взаимодействия к ключу она не держит.
    /// Объект лужи - ребёнок parent (корень модели): живёт и пропадает вместе с телом.
    /// </summary>
    public sealed class TwinsBloodPool
    {
        // Лучей по кругу на каждом радиусе.
        private const int Directions = 16;
        // Шаг радиуса при обмере места (м).
        private const float RadiusStep = 0.02f;
        // Луч пола начинается на столько выше середины лужи (м) и идёт вниз на столько.
        private const float FloorRayUp = 0.5f;
        private const float FloorRayDown = 2f;
        // Пол у края - на той же высоте, если отличается не больше этого (м).
        private const float SameFloorTolerance = 0.03f;
        // Лучи к стенам идут на такой высоте над полом (м).
        private const float WallRayHeight = 0.04f;

        private readonly Transform m_Root;
        private readonly GameObject m_Object;
        private readonly Transform m_Transform;
        private readonly MeshRenderer m_Renderer;
        private readonly float m_MeshHalfSize;
        private readonly List<Transform> m_Ignore = new();
        private readonly RaycastHit[] m_Hits = new RaycastHit[16];

        private Vector3 m_Point;
        private Vector3 m_Normal = Vector3.up;
        private Quaternion m_Rotation = Quaternion.identity;
        private float m_AllowedRadius;
        private bool m_HasFloor;
        private float m_Radius;

        /// <summary>Пол под лужей найден (для отладки и проверок).</summary>
        public bool HasFloor => m_HasFloor;

        /// <summary>Больше этого лужа на этом месте не растёт, м (для отладки и проверок).</summary>
        public float AllowedRadius => m_AllowedRadius;

        /// <summary>Радиус лужи сейчас, м (0 - не видна).</summary>
        public float Radius => m_Radius;

        /// <summary>Точка пола под серединой лужи и нормаль пола (для отладки и проверок).</summary>
        public Vector3 Point => m_Point;
        public Vector3 Normal => m_Normal;

        public Renderer Renderer => m_Renderer;

        public TwinsBloodPool(Transform parent, Mesh mesh, Material material)
        {
            m_Root = parent;
            m_Object = new GameObject("TwinsBlood_Pool");
            m_Transform = m_Object.transform;
            m_Transform.SetParent(parent, false);
            m_Object.AddComponent<MeshFilter>().sharedMesh = mesh;
            m_Renderer = m_Object.AddComponent<MeshRenderer>();
            m_Renderer.sharedMaterial = material;
            m_Renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            m_Renderer.receiveShadows = true;
            var extents = mesh != null ? mesh.bounds.extents : Vector3.one * 0.5f;
            m_MeshHalfSize = Mathf.Max(0.001f, Mathf.Max(extents.x, extents.z));
            m_Object.SetActive(false);
        }

        /// <summary>Объекты, чьи коллайдеры при обмере не в счёт, кроме модели: бот целиком (капсула над моделью), ключ.</summary>
        public void Ignore(Transform other)
        {
            if (other != null && !m_Ignore.Contains(other))
            {
                m_Ignore.Add(other);
            }
        }

        /// <summary>
        /// Найти пол под centre (мир) и обмерить место: лужа на нём растёт не больше maxRadius, не ближе keyGap к лежащему на
        /// полу ключу key (может быть null) и не меньше minRadius (иначе лужи нет). lift - на сколько выше пола, minUp - пол не
        /// круче этого (y нормали). Нет пола - false, лужи нет.
        /// </summary>
        public bool Place(Vector3 centre, float maxRadius, float minRadius, float lift, float minUp, Renderer key, float keyGap)
        {
            m_HasFloor = TryFloor(centre + Vector3.up * FloorRayUp, FloorRayUp + FloorRayDown, minUp, out var hit);

            if (!m_HasFloor)
            {
                m_AllowedRadius = 0f;
                SetRadius(0f);
                return false;
            }

            m_Normal = hit.normal;
            m_Point = hit.point;
            var forward = Vector3.ProjectOnPlane(m_Root.forward, m_Normal);

            if (forward.sqrMagnitude < 1e-6f)
            {
                forward = Vector3.ProjectOnPlane(Vector3.forward, m_Normal);
            }

            // Поворот вокруг нормали - свой у каждого места (не меняется от загрузки к загрузке).
            float yaw = Mathf.Repeat(m_Point.x * 73.1f + m_Point.z * 41.7f, 360f);
            m_Rotation = Quaternion.AngleAxis(yaw, m_Normal) * Quaternion.LookRotation(forward.normalized, m_Normal);
            m_AllowedRadius = MeasureRadius(maxRadius, minUp);

            if (key != null && key.gameObject.activeInHierarchy)
            {
                var bounds = key.bounds;

                // Ключ лежит на полу (не в руке): край лужи - не ближе keyGap к нему.
                if (bounds.min.y - m_Point.y < 0.15f)
                {
                    var closest = bounds.ClosestPoint(m_Point);
                    var flat = Vector3.ProjectOnPlane(closest - m_Point, m_Normal);
                    m_AllowedRadius = Mathf.Min(m_AllowedRadius, flat.magnitude - keyGap);
                }
            }

            if (m_AllowedRadius < minRadius)
            {
                m_AllowedRadius = 0f;
            }

            m_Transform.SetPositionAndRotation(m_Point + m_Normal * lift, m_Rotation);
            SetRadius(m_Radius);
            return true;
        }

        /// <summary>Радиус лужи (м), не больше обмеренного; 0 - лужи не видно.</summary>
        public void SetRadius(float radius)
        {
            m_Radius = Mathf.Min(Mathf.Max(0f, radius), m_AllowedRadius);
            bool isVisible = m_HasFloor && m_Radius > 0.001f;

            if (m_Object.activeSelf != isVisible)
            {
                m_Object.SetActive(isVisible);
            }

            if (!isVisible)
            {
                return;
            }

            // Меш BloodPuddle - не круг: длинная полуось равна радиусу. Масштаб в мировых метрах при любом масштабе родителя.
            float scale = m_Radius / m_MeshHalfSize;
            var parentScale = m_Transform.parent != null ? m_Transform.parent.lossyScale : Vector3.one;
            m_Transform.localScale = new Vector3(scale / Mathf.Max(1e-4f, parentScale.x), scale / Mathf.Max(1e-4f, parentScale.y), scale / Mathf.Max(1e-4f, parentScale.z));
        }

        public void Hide()
        {
            m_Radius = 0f;
            m_Object.SetActive(false);
        }

        public void Destroy()
        {
            if (m_Object != null)
            {
                Object.Destroy(m_Object);
            }
        }

        // Самый большой радиус до maxRadius, на котором по всем направлениям нет стены и пол у края на той же высоте.
        private float MeasureRadius(float maxRadius, float minUp)
        {
            var tangent = m_Rotation * Vector3.forward;
            float good = 0f;

            for (float radius = RadiusStep; radius <= maxRadius + 1e-4f; radius += RadiusStep)
            {
                for (int i = 0; i < Directions; i++)
                {
                    var direction = Quaternion.AngleAxis(i * 360f / Directions, m_Normal) * tangent;

                    if (HitsWall(m_Point + m_Normal * WallRayHeight, direction, radius))
                    {
                        return good;
                    }

                    var edge = m_Point + direction * radius;

                    if (!TryFloor(edge + m_Normal * FloorRayUp, FloorRayUp * 2f, minUp, out var floor) ||
                        Mathf.Abs(Vector3.Dot(floor.point - m_Point, m_Normal)) > SameFloorTolerance)
                    {
                        return good;
                    }
                }

                good = radius;
            }

            return Mathf.Min(good, maxRadius);
        }

        private bool HitsWall(Vector3 from, Vector3 direction, float distance)
        {
            int count = Physics.RaycastNonAlloc(from, direction, m_Hits, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

            for (int i = 0; i < count; i++)
            {
                if (!IsIgnored(m_Hits[i].collider))
                {
                    return true;
                }
            }

            return false;
        }

        // Самое высокое попадание вниз от from (не своё тело, не игрок, не триггер), если пол там не круче minUp.
        private bool TryFloor(Vector3 from, float distance, float minUp, out RaycastHit floor)
        {
            floor = default;
            int count = Physics.RaycastNonAlloc(from, Vector3.down, m_Hits, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float best = float.MinValue;

            for (int i = 0; i < count; i++)
            {
                var hit = m_Hits[i];

                if (IsIgnored(hit.collider) || hit.point.y <= best)
                {
                    continue;
                }

                best = hit.point.y;
                floor = hit;
            }

            return best > float.MinValue && floor.normal.y >= minUp;
        }

        private bool IsIgnored(Collider collider)
        {
            if (collider == null || collider is CharacterController)
            {
                return true;
            }

            var other = collider.transform;

            if (other.IsChildOf(m_Root))
            {
                return true;
            }

            foreach (var ignored in m_Ignore)
            {
                if (ignored != null && other.IsChildOf(ignored))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
