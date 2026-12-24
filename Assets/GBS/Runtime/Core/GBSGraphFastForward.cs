using System;
using System.Collections.Generic;
using GBS.Data;
using GBS.Save;
using GBS.Steps;

namespace GBS.Runtime
{
    /// <summary>
    /// Перематывает прогресс графа без проигрывания: идёт кратчайшим путём по flow-рёбрам и приводит состояние сюжета к
    /// тому, каким оно было бы у игрока, прошедшего этот путь (шаги с <see cref="IGBSFastForward"/>).
    /// Условие Start-ноды не применяется: его выставляет сама сцена (например "локация загружена"). Действия ноды, с которой
    /// начали, считаются выполненными, а действия ноды, на которой остановились, выполнит сама игра после загрузки
    /// (GBSGraphRunner продолжает граф с CurrentNodeId).
    /// </summary>
    public class GBSGraphFastForward
    {
        private readonly GBSGraphSO m_Graph;
        private readonly IStoryState m_State;

        // Последний обход: ноды по удалённости от места отправления и переход, которым в каждую пришли.
        private readonly List<GBSNodeData> m_Order = new List<GBSNodeData>();
        private readonly Dictionary<string, FlowLink> m_Arrivals = new Dictionary<string, FlowLink>();

        private readonly List<FlowLink> m_Links = new List<FlowLink>();
        private readonly List<FlowLink> m_Path = new List<FlowLink>();

        public GBSGraphFastForward(GBSGraphSO graph, IStoryState state)
        {
            m_Graph = graph;
            m_State = state;
        }

        /// <summary>
        /// Перематывает граф с места в <paramref name="progress"/> (пусто - со Start-ноды) на ноду
        /// <paramref name="targetNodeId"/>. false - пути нет, ничего не изменилось. В <paramref name="passedNodes"/>
        /// добавляются пройденные ноды по порядку: от места отправления до ноды перед целевой.
        /// </summary>
        public bool TryMoveTo(GBSGraphProgressData progress, string targetNodeId, List<GBSNodeData> passedNodes = null)
        {
            if (string.IsNullOrEmpty(targetNodeId) || !TrySearchFrom(progress) || !m_Arrivals.ContainsKey(targetNodeId))
            {
                return false;
            }

            MoveTo(progress, targetNodeId, passedNodes);
            return true;
        }

        /// <summary>
        /// Перематывает граф до конца: до ближайшей End-ноды, вместе с её действиями и исходом. End-нода недостижима - до
        /// самой дальней ноды, из которой идти некуда: граф остаётся стоять на ней. Завершённый граф не меняется.
        /// </summary>
        public void MoveToEnd(GBSGraphProgressData progress)
        {
            if (progress == null || progress.IsCompleted || !TrySearchFrom(progress))
            {
                return;
            }

            var endNode = FindNearestEndNode();

            if (endNode == null)
            {
                MoveTo(progress, FindFarthestNode().Id, null);
                return;
            }

            MoveTo(progress, endNode.Id, null);

            if (m_Path.Count > 0)
            {
                FastForwardActions(endNode);
            }

            progress.IsCompleted = true;
            progress.Outcome = endNode.OutcomeKey;
        }

        private void MoveTo(GBSGraphProgressData progress, string targetNodeId, List<GBSNodeData> passedNodes)
        {
            BuildPath(targetNodeId);

            for (int i = 0; i < m_Path.Count; i++)
            {
                var link = m_Path[i];
                passedNodes?.Add(link.From);

                if (i > 0)
                {
                    FastForwardActions(link.From);
                }

                (link.Condition as IGBSFastForward)?.FastForward(m_State);
            }

            progress.GraphId = m_Graph.GraphId;
            progress.GraphName = m_Graph.GraphName;
            progress.CurrentNodeId = targetNodeId;
            progress.IsCompleted = false;
            progress.Outcome = string.Empty;
        }

        private void FastForwardActions(GBSNodeData node)
        {
            var actions = GetActions(node);

            if (actions == null)
            {
                return;
            }

            for (int i = 0; i < actions.Count; i++)
            {
                (actions[i] as IGBSFastForward)?.FastForward(m_State);
            }
        }

        private static IReadOnlyList<GBSAction> GetActions(GBSNodeData node)
        {
            switch (node)
            {
                case GBSStoryNodeData storyNode: return storyNode.GetActions();
                case GBSEndNodeData endNode: return endNode.GetActions();
                default: return null;
            }
        }

        /// <summary>
        /// Обход графа в ширину от места в прогрессе. Места нет или его ноды больше нет в графе - от Start-ноды, как и сам
        /// раннер. false - начать не с чего.
        /// </summary>
        private bool TrySearchFrom(GBSGraphProgressData progress)
        {
            if (progress == null)
            {
                return false;
            }

            var startNode = m_Graph.GetNode(progress.CurrentNodeId) ?? m_Graph.GetStartNode();

            if (startNode == null)
            {
                return false;
            }

            m_Order.Clear();
            m_Arrivals.Clear();
            m_Order.Add(startNode);
            m_Arrivals.Add(startNode.Id, default);

            // Список растёт по ходу обхода - он же и очередь. Посещённая нода второй раз не добавляется, циклы не страшны.
            for (int i = 0; i < m_Order.Count; i++)
            {
                CollectLinks(m_Order[i]);

                for (int j = 0; j < m_Links.Count; j++)
                {
                    if (m_Arrivals.TryAdd(m_Links[j].To.Id, m_Links[j]))
                    {
                        m_Order.Add(m_Links[j].To);
                    }
                }
            }

            return true;
        }

        private void BuildPath(string targetNodeId)
        {
            m_Path.Clear();
            var link = m_Arrivals[targetNodeId];

            // У места отправления перехода нет.
            while (link.From != null)
            {
                m_Path.Add(link);
                link = m_Arrivals[link.From.Id];
            }

            m_Path.Reverse();
        }

        private GBSEndNodeData FindNearestEndNode()
        {
            for (int i = 0; i < m_Order.Count; i++)
            {
                if (m_Order[i] is GBSEndNodeData endNode)
                {
                    return endNode;
                }
            }

            return null;
        }

        /// <summary>
        /// Самая дальняя нода обхода, из которой идти некуда; таких нет (граф ходит по кругу) - просто самая дальняя.
        /// </summary>
        private GBSNodeData FindFarthestNode()
        {
            for (int i = m_Order.Count - 1; i >= 0; i--)
            {
                CollectLinks(m_Order[i]);

                if (m_Links.Count == 0)
                {
                    return m_Order[i];
                }
            }

            return m_Order[m_Order.Count - 1];
        }

        private void CollectLinks(GBSNodeData node)
        {
            m_Links.Clear();

            switch (node)
            {
                case GBSStartNodeData _:
                    AddLink(node, GBSPortId.Out, null);
                    break;

                case GBSStoryNodeData storyNode:
                    for (int i = 0; i < storyNode.Branches.Count; i++)
                    {
                        AddLink(node, storyNode.Branches[i].Id, storyNode.Branches[i].GetCondition());
                    }

                    break;

                case GBSGraphCompletedNodeData _:
                    AddOutcomeLinks(node);
                    AddLink(node, GBSPortId.FlowOut, null);
                    break;
            }
        }

        // Выходы по исходам целевого графа. С каким исходом он завершился, перемотка не знает - подходит любой выход.
        private void AddOutcomeLinks(GBSNodeData node)
        {
            var edges = m_Graph.Edges;

            for (int i = 0; i < edges.Count; i++)
            {
                var edge = edges[i];

                if (edge != null && edge.FromNodeId == node.Id && edge.FromPortId != null
                    && edge.FromPortId.EndsWith(GBSPortId.OutcomeFlowSuffix, StringComparison.Ordinal))
                {
                    AddLink(node, edge.FromPortId, null);
                }
            }
        }

        private void AddLink(GBSNodeData node, string portId, GBSCondition condition)
        {
            var edge = m_Graph.GetEdgeFrom(node.Id, portId);
            var target = edge != null ? m_Graph.GetNode(edge.ToNodeId) : null;

            if (target != null)
            {
                m_Links.Add(new FlowLink(node, condition, target));
            }
        }

        /// <summary>Переход по flow-ребру: откуда, при каком условии (null - без условия) и куда.</summary>
        private readonly struct FlowLink
        {
            public readonly GBSNodeData From;
            public readonly GBSCondition Condition;
            public readonly GBSNodeData To;

            public FlowLink(GBSNodeData from, GBSCondition condition, GBSNodeData to)
            {
                From = from;
                Condition = condition;
                To = to;
            }
        }
    }
}
