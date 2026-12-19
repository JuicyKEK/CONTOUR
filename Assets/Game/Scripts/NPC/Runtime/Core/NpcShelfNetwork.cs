using System;
using System.Collections.Generic;
using Game.Scripts.NPC.Runtime.Controllers;
using UnityEngine;

namespace Game.Scripts.NPC.Runtime.Core
{
    /// <summary>
    /// Верх стеллажей для охоты поверху (NpcShelfHuntState): линии верха (NpcShelfLane) и перелёты между ними. Перелёт - с
    /// точки одной линии на ближайшую к ней точку другой, если между ними от Min Leap до Max Leap метров по горизонтали
    /// (места перелёта ищутся по линии с шагом Sample Step). Путь к цели - самый быстрый: бег по линиям и перелёты
    /// (Дейкстра по точкам перелётов). Строится один раз - когда охота началась (линии к этому времени на местах).
    /// </summary>
    public sealed class NpcShelfNetwork
    {
        public enum StepKind
        {
            /// <summary>Бег по линии Lane до точки S.</summary>
            Run,

            /// <summary>Перелёт с точки S линии Lane на точку ToS линии ToLane.</summary>
            Leap
        }

        public struct Step
        {
            public StepKind Kind;
            public int Lane;
            public float S;
            public int ToLane;
            public float ToS;
        }

        /// <summary>Цель пути: точка S линии Lane; ExtraCost - добавка к цене пути до неё (с), чтобы одни цели были хуже других.</summary>
        public struct Goal
        {
            public int Lane;
            public float S;
            public float ExtraCost;
        }

        private struct LaneData
        {
            public Vector3 Start;
            public Vector3 Direction;
            public float Min;
            public float Max;
        }

        private struct LeapData
        {
            public int From;
            public float FromS;
            public int To;
            public float ToS;
            public float Distance;
        }

        private struct Node
        {
            public int Lane;
            public float S;
        }

        private readonly LaneData[] m_Lanes;
        private readonly List<LeapData> m_Leaps = new();
        private readonly List<Node> m_Nodes = new();
        private readonly List<int>[] m_LaneNodes;
        // Для каждой точки: перелёт, который с неё начинается (-1 - нет).
        private readonly List<int> m_NodeLeap = new();
        // Место каждой точки в списке точек её линии (по s).
        private int[] m_Place = Array.Empty<int>();
        private float[] m_Cost = Array.Empty<float>();
        private int[] m_Previous = Array.Empty<int>();
        private int[] m_PreviousLeap = Array.Empty<int>();
        private bool[] m_IsDone = Array.Empty<bool>();

        /// <param name="lanes">Линии верха.</param>
        /// <param name="endMargin">Сколько метров от концов линии корень бота не доходит.</param>
        /// <param name="minLeap">Ближе этого (м) перелётов нет - соседние линии одного ряда.</param>
        /// <param name="maxLeap">Дальше этого (м) бот не перелетает.</param>
        /// <param name="sampleStep">Шаг (м), с которым по линии ищутся места перелёта.</param>
        public NpcShelfNetwork(IReadOnlyList<NpcShelfLane> lanes, float endMargin, float minLeap, float maxLeap, float sampleStep)
        {
            int count = lanes?.Count ?? 0;
            m_Lanes = new LaneData[count];
            m_LaneNodes = new List<int>[count];

            for (int i = 0; i < count; i++)
            {
                var start = lanes[i].StartPosition;
                var direction = lanes[i].EndPosition - start;
                direction.y = 0f;
                float length = direction.magnitude;
                float margin = Mathf.Min(endMargin, length * 0.5f);

                m_Lanes[i] = new LaneData
                {
                    Start = start,
                    Direction = length > 0.0001f ? direction / length : Vector3.forward,
                    Min = margin,
                    Max = length - margin
                };
                m_LaneNodes[i] = new List<int>();
            }

            float step = Mathf.Max(0.1f, sampleStep);

            for (int from = 0; from < count; from++)
            {
                for (int to = 0; to < count; to++)
                {
                    if (from == to)
                    {
                        continue;
                    }

                    var lane = m_Lanes[from];

                    for (float s = lane.Min; s <= lane.Max + 0.001f; s += step)
                    {
                        float fromS = Mathf.Min(s, lane.Max);
                        var point = Point(from, fromS);
                        float toS = Clamp(to, Along(to, point));
                        float distance = Flat(Point(to, toS) - point).magnitude;

                        if (distance >= minLeap && distance <= maxLeap)
                        {
                            m_Leaps.Add(new LeapData { From = from, FromS = fromS, To = to, ToS = toS, Distance = distance });
                        }
                    }
                }
            }
        }

        public int LaneCount => m_Lanes.Length;
        public int LeapCount => m_Leaps.Count;

        /// <summary>Точка линии на расстоянии s (м) от её начала.</summary>
        public Vector3 Point(int lane, float s)
        {
            return m_Lanes[lane].Start + m_Lanes[lane].Direction * s;
        }

        /// <summary>Направление линии (по горизонтали).</summary>
        public Vector3 Direction(int lane)
        {
            return m_Lanes[lane].Direction;
        }

        /// <summary>s в пределах линии (без концов, End Margin).</summary>
        public float Clamp(int lane, float s)
        {
            return Mathf.Clamp(s, m_Lanes[lane].Min, m_Lanes[lane].Max);
        }

        /// <summary>Где по линии (м от её начала, без ограничений) проекция точки.</summary>
        public float Along(int lane, Vector3 position)
        {
            return Vector3.Dot(Flat(position - m_Lanes[lane].Start), m_Lanes[lane].Direction);
        }

        /// <summary>Расстояние по горизонтали от точки до линии (до ближайшей её точки s в пределах линии).</summary>
        public float Distance(int lane, Vector3 position, out float s)
        {
            s = Clamp(lane, Along(lane, position));
            return Flat(position - Point(lane, s)).magnitude;
        }

        /// <summary>Ближайшая к точке линия (по пространству) и место на ней.</summary>
        public bool TryFindNearest(Vector3 position, out int lane, out float s)
        {
            lane = -1;
            s = 0f;
            float best = float.MaxValue;

            for (int i = 0; i < m_Lanes.Length; i++)
            {
                float along = Clamp(i, Along(i, position));
                float distance = (position - Point(i, along)).sqrMagnitude;

                if (distance < best)
                {
                    best = distance;
                    lane = i;
                    s = along;
                }
            }

            return lane >= 0;
        }

        /// <summary>
        /// Самый быстрый путь от точки s линии lane до одной из целей (бег со скоростью runSpeed, перелёт - leapSeconds(его длина)
        /// секунд). path - шаги пути, goalIndex - до какой цели. False - ни до одной цели пути нет.
        /// </summary>
        public bool TryPlan(int lane, float s, IReadOnlyList<Goal> goals, float runSpeed, Func<float, float> leapSeconds,
            List<Step> path, out int goalIndex)
        {
            goalIndex = -1;
            path.Clear();

            if (lane < 0 || lane >= m_Lanes.Length || goals == null || goals.Count == 0)
            {
                return false;
            }

            BuildNodes(lane, s, goals);
            int nodeCount = m_Nodes.Count;
            float speed = Mathf.Max(0.01f, runSpeed);

            for (int i = 0; i < nodeCount; i++)
            {
                m_Cost[i] = float.MaxValue;
                m_Previous[i] = -1;
                m_PreviousLeap[i] = -1;
                m_IsDone[i] = false;
            }

            m_Cost[0] = 0f;

            // Дейкстра: точек немного (точки перелётов, старт и цели) - выбор ближайшей перебором.
            while (true)
            {
                int current = -1;
                float currentCost = float.MaxValue;

                for (int i = 0; i < nodeCount; i++)
                {
                    if (!m_IsDone[i] && m_Cost[i] < currentCost)
                    {
                        currentCost = m_Cost[i];
                        current = i;
                    }
                }

                if (current < 0)
                {
                    break;
                }

                m_IsDone[current] = true;
                var node = m_Nodes[current];
                var laneNodes = m_LaneNodes[node.Lane];
                int place = m_Place[current];

                // Бег по линии к соседним точкам.
                for (int side = -1; side <= 1; side += 2)
                {
                    int neighbourPlace = place + side;

                    if (neighbourPlace >= 0 && neighbourPlace < laneNodes.Count)
                    {
                        int neighbour = laneNodes[neighbourPlace];
                        Relax(current, neighbour, Mathf.Abs(m_Nodes[neighbour].S - node.S) / speed, -1);
                    }
                }

                // Перелёт с этой точки (точка "куда" - следующая за ней).
                int leap = m_NodeLeap[current];

                if (leap >= 0)
                {
                    float seconds = leapSeconds != null ? leapSeconds(m_Leaps[leap].Distance) : m_Leaps[leap].Distance;
                    Relax(current, current + 1, Mathf.Max(0.01f, seconds), leap);
                }
            }

            float bestTotal = float.MaxValue;

            for (int g = 0; g < goals.Count; g++)
            {
                float total = m_Cost[1 + g] + goals[g].ExtraCost;

                if (m_Cost[1 + g] < float.MaxValue && total < bestTotal)
                {
                    bestTotal = total;
                    goalIndex = g;
                }
            }

            if (goalIndex < 0)
            {
                return false;
            }

            BuildPath(1 + goalIndex, path);
            return true;
        }

        private void BuildNodes(int lane, float s, IReadOnlyList<Goal> goals)
        {
            m_Nodes.Clear();
            m_NodeLeap.Clear();

            foreach (var laneNodes in m_LaneNodes)
            {
                laneNodes.Clear();
            }

            AddNode(lane, Clamp(lane, s), -1);

            foreach (var goal in goals)
            {
                AddNode(goal.Lane, Clamp(goal.Lane, goal.S), -1);
            }

            // У каждого перелёта две точки: откуда и куда (точка "куда" - следующая за точкой "откуда").
            for (int k = 0; k < m_Leaps.Count; k++)
            {
                AddNode(m_Leaps[k].From, m_Leaps[k].FromS, k);
                AddNode(m_Leaps[k].To, m_Leaps[k].ToS, -1);
            }

            int count = m_Nodes.Count;

            if (m_Cost.Length < count)
            {
                m_Cost = new float[count];
                m_Previous = new int[count];
                m_PreviousLeap = new int[count];
                m_IsDone = new bool[count];
                m_Place = new int[count];
            }

            foreach (var laneNodes in m_LaneNodes)
            {
                laneNodes.Sort((a, b) => m_Nodes[a].S.CompareTo(m_Nodes[b].S));

                for (int i = 0; i < laneNodes.Count; i++)
                {
                    m_Place[laneNodes[i]] = i;
                }
            }
        }

        private void AddNode(int lane, float s, int leap)
        {
            int index = m_Nodes.Count;
            m_Nodes.Add(new Node { Lane = lane, S = s });
            m_NodeLeap.Add(leap);
            m_LaneNodes[lane].Add(index);
        }

        private void Relax(int from, int to, float cost, int leap)
        {
            if (m_IsDone[to])
            {
                return;
            }

            float total = m_Cost[from] + cost;

            if (total < m_Cost[to])
            {
                m_Cost[to] = total;
                m_Previous[to] = from;
                m_PreviousLeap[to] = leap;
            }
        }

        private void BuildPath(int goalNode, List<Step> path)
        {
            var reversed = new List<Step>();
            int node = goalNode;

            while (node > 0 && m_Previous[node] >= 0)
            {
                int previous = m_Previous[node];
                int leap = m_PreviousLeap[node];

                if (leap >= 0)
                {
                    var data = m_Leaps[leap];
                    reversed.Add(new Step { Kind = StepKind.Leap, Lane = data.From, S = data.FromS, ToLane = data.To, ToS = data.ToS });
                }
                else
                {
                    reversed.Add(new Step { Kind = StepKind.Run, Lane = m_Nodes[node].Lane, S = m_Nodes[node].S });
                }

                node = previous;
            }

            // С начала; подряд идущие отрезки бега по одной линии - один бег до последней точки.
            for (int i = reversed.Count - 1; i >= 0; i--)
            {
                var step = reversed[i];

                if (step.Kind == StepKind.Run && path.Count > 0 && path[path.Count - 1].Kind == StepKind.Run
                    && path[path.Count - 1].Lane == step.Lane)
                {
                    path[path.Count - 1] = step;
                    continue;
                }

                path.Add(step);
            }
        }

        private static Vector3 Flat(Vector3 vector)
        {
            vector.y = 0f;
            return vector;
        }
    }
}
