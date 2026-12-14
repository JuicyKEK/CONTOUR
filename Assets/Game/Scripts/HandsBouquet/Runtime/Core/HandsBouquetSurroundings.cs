using System.Collections.Generic;
using UnityEngine;

namespace Game.Scripts.HandsBouquet.Core
{
    /// <summary>
    /// Что вокруг игрока: где пол, куда можно упасть, чтобы глаза не оказались в стене или в мебели, и куда букету бежать.
    /// Сам игрок, сам букет и триггеры препятствиями не считаются.
    /// </summary>
    public class HandsBouquetSurroundings
    {
        private const float EyesRadius = 0.12f;
        private const float BodyRadius = 0.2f;
        // Тело букета проверяется не ниже этой высоты над полом, чтобы не задеть сам пол.
        private const float BodyHeight = 0.3f;
        // Бегущему букету нужно место и для расставленных рук. Порожки и мусор на полу ему не мешают.
        private const float RunRadius = 0.3f;
        private const float RunHeight = 0.4f;
        // Пол там, где игрок упадёт, и под букетом может отличаться от пола под игроком не больше чем на столько.
        private const float FloorStep = 0.25f;
        private const float FloorProbe = 0.6f;
        private const float RunFloorCheckStep = 0.5f;
        // Какие точки проверять, видно ли предмет: углы его габаритов, чуть сжатых к центру.
        private const float SightCorners = 0.8f;

        // Насколько плохо, если точка занята: глаза игрока в стене - нельзя, букет в мебели - лучше не надо.
        private const float EyesBlockedCost = 10f;
        private const float BodyBlockedCost = 1f;

        private readonly Transform[] m_Ignored;
        private readonly Collider[] m_Overlaps = new Collider[32];
        private readonly RaycastHit[] m_Hits = new RaycastHit[32];

        public HandsBouquetSurroundings(params Transform[] ignored)
        {
            m_Ignored = ignored;
        }

        public bool TryFindFloor(Vector3 from, float distance, out float height)
        {
            bool isFound = TryCast(new Ray(from, Vector3.down), 0f, distance, out var hit);
            height = hit.point.y;
            return isFound;
        }

        /// <summary>
        /// Где играть сцену: точка пола и поворот (вперёд - туда, куда смотрит игрок). floorPoint - пол под игроком,
        /// yaw - куда он смотрит сейчас, пути глаз игрока и тела букета - в координатах сцены. Лучшее место - то, где пути
        /// свободны, а поворачивать и сдвигать сцену пришлось меньше всего.
        /// </summary>
        public Pose FindPlace(Vector3 floorPoint, Quaternion yaw, IReadOnlyList<Vector3> eyesPath, IReadOnlyList<Vector3> bodyPath)
        {
            var best = new Pose(floorPoint, yaw);
            float bestCost = float.MaxValue;

            for (float shift = 0f; shift < 0.65f; shift += 0.2f)
            {
                for (int i = 0; i <= 24; i++)
                {
                    // 0, 15, -15, 30, -30...
                    float turn = (i + 1) / 2 * (i % 2 == 0 ? -15f : 15f);
                    float cost = Mathf.Abs(turn) / 90f + shift;

                    if (cost >= bestCost)
                    {
                        continue;
                    }

                    var rotation = Quaternion.AngleAxis(turn, Vector3.up) * yaw;
                    var place = new Pose(floorPoint + rotation * Vector3.forward * shift, rotation);
                    cost += GetBlockedCost(place, eyesPath, EyesRadius, EyesRadius, EyesBlockedCost, bestCost - cost);

                    if (cost < bestCost)
                    {
                        cost += GetBlockedCost(place, bodyPath, BodyRadius, BodyHeight, BodyBlockedCost, bestCost - cost);
                    }

                    if (cost < bestCost)
                    {
                        bestCost = cost;
                        best = place;
                    }
                }
            }

            return best;
        }

        /// <summary>
        /// Куда бежать: поворот вокруг вертикали, градусы. Чем свободнее впереди и чем меньше поворачивать от heading,
        /// тем лучше.
        /// </summary>
        public float FindHeading(Vector3 position, float heading, float distance)
        {
            float best = heading;
            float bestScore = float.MinValue;

            for (int i = 0; i <= 18; i++)
            {
                float turn = (i + 1) / 2 * (i % 2 == 0 ? -20f : 20f);
                float score = GetFreeDistance(position, heading + turn, distance) / distance - Mathf.Abs(turn) / 240f;

                if (score > bestScore)
                {
                    bestScore = score;
                    best = heading + turn;
                }
            }

            return best;
        }

        /// <summary>
        /// Сколько метров букет пробежит по прямой, пока не упрётся или не кончится пол (не больше distance).
        /// </summary>
        public float GetFreeDistance(Vector3 position, float heading, float distance)
        {
            var direction = Quaternion.AngleAxis(heading, Vector3.up) * Vector3.forward;

            if (TryCast(new Ray(position + Vector3.up * RunHeight, direction), RunRadius, distance, out var hit))
            {
                distance = hit.distance;
            }

            for (float passed = RunFloorCheckStep; passed <= distance; passed += RunFloorCheckStep)
            {
                if (!HasFloor(position + direction * passed, position.y))
                {
                    return passed - RunFloorCheckStep;
                }
            }

            return distance;
        }

        /// <summary>
        /// Предмет в кадре камеры и закрыт не весь.
        /// </summary>
        public bool IsSeen(Camera camera, Bounds bounds)
        {
            if (!GeometryUtility.TestPlanesAABB(GeometryUtility.CalculateFrustumPlanes(camera), bounds))
            {
                return false;
            }

            var from = camera.transform.position;

            if (IsInSight(from, bounds.center))
            {
                return true;
            }

            for (int i = 0; i < 8; i++)
            {
                var corner = new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f);

                if (IsInSight(from, bounds.center + Vector3.Scale(bounds.extents, corner) * SightCorners))
                {
                    return true;
                }
            }

            return false;
        }

        private bool IsInSight(Vector3 from, Vector3 point)
        {
            return !TryCast(new Ray(from, point - from), 0f, (point - from).magnitude, out _);
        }

        // Сумма штрафов за занятые точки пути и за пол не на том уровне в его конце. Больше limit - дальше не считаем.
        private float GetBlockedCost(Pose place, IReadOnlyList<Vector3> path, float radius, float minHeight, float pointCost, float limit)
        {
            float cost = 0f;

            for (int i = 0; i < path.Count && cost < limit; i++)
            {
                var point = path[i];
                point.y = Mathf.Max(point.y, minHeight + 0.02f);

                if (IsBlocked(place.position + place.rotation * point, radius))
                {
                    cost += pointCost;
                }
            }

            if (!HasFloor(place.position + place.rotation * path[path.Count - 1], place.position.y))
            {
                cost += pointCost * 10f;
            }

            return cost;
        }

        private bool HasFloor(Vector3 point, float height)
        {
            point.y = height + FloorProbe;
            return TryFindFloor(point, FloorProbe * 2f, out float floor) && Mathf.Abs(floor - height) <= FloorStep;
        }

        private bool IsBlocked(Vector3 point, float radius)
        {
            int count = Physics.OverlapSphereNonAlloc(point, radius, m_Overlaps, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);

            for (int i = 0; i < count; i++)
            {
                if (!IsIgnored(m_Overlaps[i].transform))
                {
                    return true;
                }
            }

            return false;
        }

        private bool TryCast(Ray ray, float radius, float distance, out RaycastHit nearest)
        {
            int count = radius > 0f
                ? Physics.SphereCastNonAlloc(ray, radius, m_Hits, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                : Physics.RaycastNonAlloc(ray, m_Hits, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

            nearest = default;
            bool isFound = false;

            for (int i = 0; i < count; i++)
            {
                var hit = m_Hits[i];

                // Расстояние 0 - шар касался этого ещё в начале: из такого места букет должен мочь уйти.
                if ((radius > 0f && hit.distance <= 0f) || (isFound && hit.distance >= nearest.distance) || IsIgnored(hit.transform))
                {
                    continue;
                }

                nearest = hit;
                isFound = true;
            }

            return isFound;
        }

        private bool IsIgnored(Transform target)
        {
            foreach (var ignored in m_Ignored)
            {
                if (ignored != null && target.IsChildOf(ignored))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
