using System.Collections.Generic;
using GBS.Data;
using GBS.Utility;
using UnityEditor.Experimental.GraphView;
using UnityEngine.UIElements;

namespace GBS.Elements
{
    /// <summary>
    /// Булев сигнал "указанный граф пройден до конца".
    /// Используется двумя способами:
    ///  1) как условие: порт "Value" тянется в "Start If" стартовой ноды или в Boolean Operation;
    ///  2) как ожидание внутри потока: flow-вход "In" -> нода ждёт завершения
    ///     указанного графа -> сюжет уходит дальше по flow-выходу.
    /// Для каждого исхода целевого графа (End-нода с ключом) есть свой flow-выход и свой булев выход:
    /// по ним сюжет ветвится в зависимости от того, каким итогом завершился граф. "Out" / "Value" - любой исход.
    /// </summary>
    public class GBSGraphCompletedNode : GBSNode
    {
        private readonly List<string> m_OutcomePortIds = new List<string>();

        private GBSGraphSO m_TargetGraph;

        public override GBSNodeType NodeType => GBSNodeType.GraphCompleted;

        protected override string DefaultName => "Graph Completed";

        public override void Draw()
        {
            title = "GRAPH COMPLETED";

            var flowInPort = CreatePort(GBSPortId.In, Direction.Input, Port.Capacity.Multi, typeof(GBSFlow), "In");
            inputContainer.Add(flowInPort);

            var flowOutPort = CreatePort(GBSPortId.FlowOut, Direction.Output, Port.Capacity.Single, typeof(GBSFlow), "Out (any)");
            outputContainer.Add(flowOutPort);

            var outPort = CreatePort(GBSPortId.Out, Direction.Output, Port.Capacity.Multi, typeof(bool), "Value (any)");
            outputContainer.Add(outPort);

            var graphField = GBSElementUtility.CreateObjectField(
                typeof(GBSGraphSO),
                m_TargetGraph,
                callback =>
                {
                    m_TargetGraph = callback.newValue as GBSGraphSO;
                    RefreshOutcomePorts();
                });

            var refreshButton = new Button(RefreshOutcomePorts)
            {
                text = "Refresh Outcomes",
                tooltip = "Перечитать End-ноды целевого графа (если у них поменялись ключи исхода)."
            };

            var container = GBSElementUtility.CreateColumn();
            container.style.minWidth = 0;
            container.Add(graphField);
            container.Add(refreshButton);

            extensionContainer.Add(container);

            RefreshOutcomePorts();

            expanded = true;

            RefreshExpandedState();
            RefreshPorts();
        }

        public override void LoadFrom(GBSNodeData data)
        {
            base.LoadFrom(data);

            if (data is GBSGraphCompletedNodeData graphData)
            {
                m_TargetGraph = graphData.TargetGraph;
            }
        }

        public override GBSNodeData Save()
        {
            var data = new GBSGraphCompletedNodeData
            {
                TargetGraph = m_TargetGraph
            };

            PopulateBaseData(data);

            return data;
        }

        /// <summary>
        /// Выходы по исходам целевого графа: id порта = id End-ноды, подпись = ключ исхода.
        /// Порты оставшихся End-нод сохраняются вместе со связями; порты удалённых End-нод (или другого графа) убираются.
        /// </summary>
        private void RefreshOutcomePorts()
        {
            var wanted = new List<(string flowId, string valueId, string key)>();

            if (m_TargetGraph != null)
            {
                var nodes = m_TargetGraph.Nodes;

                for (int i = 0; i < nodes.Count; i++)
                {
                    if (nodes[i] is GBSEndNodeData endNode && !string.IsNullOrEmpty(endNode.OutcomeKey))
                    {
                        wanted.Add((GBSPortId.OutcomeFlow(endNode.Id), GBSPortId.OutcomeValue(endNode.Id), endNode.OutcomeKey));
                    }
                }
            }

            var keep = new HashSet<string>();

            foreach (var outcome in wanted)
            {
                keep.Add(outcome.flowId);
                keep.Add(outcome.valueId);
            }

            for (int i = m_OutcomePortIds.Count - 1; i >= 0; i--)
            {
                if (!keep.Contains(m_OutcomePortIds[i]))
                {
                    RemovePort(m_OutcomePortIds[i]);
                    m_OutcomePortIds.RemoveAt(i);
                }
            }

            foreach (var outcome in wanted)
            {
                AddOrRenameOutcomePort(outcome.flowId, typeof(GBSFlow), Port.Capacity.Single, "→ " + outcome.key);
                AddOrRenameOutcomePort(outcome.valueId, typeof(bool), Port.Capacity.Multi, outcome.key);
            }

            RefreshPorts();
        }

        private void AddOrRenameOutcomePort(string portId, System.Type portType, Port.Capacity capacity, string label)
        {
            var existing = GetPort(portId);

            if (existing != null)
            {
                existing.portName = label;
                return;
            }

            var port = CreatePort(portId, Direction.Output, capacity, portType, label);
            outputContainer.Add(port);
            m_OutcomePortIds.Add(portId);
        }
    }
}
