using System.Collections.Generic;
using Game.Scripts.NPC.Runtime.Controllers;
using Game.Scripts.NPC.Runtime.Core;
using UnityEngine;
using UnityEngine.AI;

namespace Game.Scripts.NPC.Behaviours.Flesh
{
    /// <summary>
    /// Морозильник глазами Flesh_3: где он может стоять (NavMesh его типа агента), докуда дойдёт и где граница.
    /// Граница - область морозильника (коллайдеры NpcSearchArea): за дверью на кухню игрок вне её и в безопасности.
    /// Области нет - граница только по NavMesh бота (с него бот не сходит), места ищутся вокруг места появления.
    /// Стены и столы двигают - перепекают NavMesh, и всё работает без правки точек: точек нет.
    /// </summary>
    public sealed class FleshArena
    {
        // В каком радиусе (м) от случайной точки искать NavMesh бота. Островки на крышках и полках отсекает замер пути.
        private const float PlaceSampleDistance = 1.5f;
        // Где встать ближе всего к игроку (он между столами, у стены, за дверью) - в этом радиусе (м).
        private const float NearSampleDistance = 6f;
        // Сколько раз пробовать случайную точку, чтобы попасть на NavMesh бота.
        private const int RandomAttempts = 6;
        // Точка в области: по горизонтали; высота - в пределах области (триггер может начинаться выше пола).
        private const float FloorLift = 0.5f;
        private const float InsideTolerance = 0.01f;

        private readonly NpcBlackboard m_Blackboard;
        private readonly List<Collider> m_Area = new();
        private readonly float m_TotalWeight;
        private readonly Vector3 m_Home;
        private readonly float m_HomeRadius;
        private readonly NavMeshQueryFilter m_Filter;
        private readonly NpcPathMeter m_PathMeter = new();

        /// <param name="area">Область морозильника. Null - границы нет.</param>
        /// <param name="homeRadius">Области нет: места - в этом радиусе (м) от места появления.</param>
        public FleshArena(NpcBlackboard blackboard, NpcSearchArea area, float homeRadius)
        {
            m_Blackboard = blackboard;
            m_Home = blackboard.Self.position;
            m_HomeRadius = homeRadius;
            var agent = blackboard.Agent;
            m_Filter = new NavMeshQueryFilter
            {
                agentTypeID = agent != null ? agent.agentTypeID : 0,
                areaMask = agent != null ? agent.areaMask : NavMesh.AllAreas
            };

            if (area == null)
            {
                return;
            }

            m_Area.AddRange(area.Colliders);

            for (int i = 0; i < m_Area.Count; i++)
            {
                m_TotalWeight += Weight(m_Area[i]);
            }
        }

        public bool HasBorder => m_Area.Count > 0;

        public Vector3 Bot => m_Blackboard.Self.position;

        /// <summary>Точка внутри морозильника. Границы нет - везде внутри.</summary>
        public bool Contains(Vector3 point)
        {
            if (m_Area.Count == 0)
            {
                return true;
            }

            for (int i = 0; i < m_Area.Count; i++)
            {
                var area = m_Area[i];

                if (area == null)
                {
                    continue;
                }

                var bounds = area.bounds;
                var lifted = point;
                lifted.y = Mathf.Clamp(point.y + FloorLift, bounds.min.y, bounds.max.y);

                if ((area.ClosestPoint(lifted) - lifted).sqrMagnitude <= InsideTolerance * InsideTolerance)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Место на NavMesh бота, ближайшее к point (не дальше 6 м). False - рядом встать негде.</summary>
        public bool TryGetNearestPlace(Vector3 point, out Vector3 place)
        {
            return TrySample(point, NearSampleDistance, out place);
        }

        /// <summary>Случайное место на NavMesh бота внутри морозильника (без замера пути).</summary>
        public bool TryGetRandomPlace(out Vector3 place)
        {
            for (int i = 0; i < RandomAttempts; i++)
            {
                var point = GetRandomPoint();

                if (TrySample(point, PlaceSampleDistance, out place) && Contains(place))
                {
                    return true;
                }
            }

            place = Bot;
            return false;
        }

        /// <summary>Длина пути бота до места. False - целого пути нет.</summary>
        public bool TryMeasurePath(Vector3 place, out float length)
        {
            return m_PathMeter.TryMeasure(m_Blackboard.Agent, Bot, place, out length);
        }

        /// <summary>Место на NavMesh бота не дальше distance от point (без замера пути).</summary>
        public bool TrySamplePlace(Vector3 point, float distance, out Vector3 place)
        {
            return TrySample(point, distance, out place);
        }

        /// <summary>Бот дойдёт до места целым путём (место на островке крышки или за стеной - нет).</summary>
        public bool IsReachable(Vector3 place)
        {
            return TryMeasurePath(place, out _);
        }

        private bool TrySample(Vector3 point, float distance, out Vector3 place)
        {
            if (NavMesh.SamplePosition(point, out var hit, distance, m_Filter))
            {
                place = hit.position;
                return true;
            }

            place = point;
            return false;
        }

        // Пол ровный: точка - на высоте бота. Крупные части области выпадают чаще.
        private Vector3 GetRandomPoint()
        {
            float floor = Bot.y;

            if (m_Area.Count == 0 || m_TotalWeight <= 0f)
            {
                var circle = Random.insideUnitCircle * m_HomeRadius;
                return new Vector3(m_Home.x + circle.x, floor, m_Home.z + circle.y);
            }

            float pick = Random.value * m_TotalWeight;
            var area = m_Area[m_Area.Count - 1];

            for (int i = 0; i < m_Area.Count; i++)
            {
                pick -= Weight(m_Area[i]);

                if (pick <= 0f)
                {
                    area = m_Area[i];
                    break;
                }
            }

            var bounds = area != null ? area.bounds : new Bounds(m_Home, Vector3.zero);
            return new Vector3(Random.Range(bounds.min.x, bounds.max.x), floor, Random.Range(bounds.min.z, bounds.max.z));
        }

        private static float Weight(Collider area)
        {
            if (area == null)
            {
                return 0f;
            }

            var size = area.bounds.size;
            return size.x * size.z;
        }
    }
}
