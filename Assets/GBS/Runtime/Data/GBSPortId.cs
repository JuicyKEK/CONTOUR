namespace GBS.Data
{
    /// <summary>
    /// Идентификаторы портов нод. Связи (GBSEdgeData) сохраняются как
    /// пара (NodeId, PortId), поэтому идентификаторы обязаны быть стабильными.
    /// </summary>
    public static class GBSPortId
    {
        public const string In = "in";
        public const string Out = "out";
        public const string Gate = "gate";

        /// <summary>Flow-выход ноды, которая умеет стоять внутри потока сюжета (Graph Completed).</summary>
        public const string FlowOut = "flowOut";

        public const string ConditionSuffix = "#cond";
        public const string LogicInputPrefix = "in";

        public static string BranchCondition(string branchId)
        {
            return branchId + ConditionSuffix;
        }

        public static string LogicInput(int index)
        {
            return LogicInputPrefix + index;
        }

        // Выходы ноды Graph Completed по исходам целевого графа: Id End-ноды + суффикс (flow / bool).
        public const string OutcomeFlowSuffix = "#outcomeFlow";
        public const string OutcomeValueSuffix = "#outcomeValue";

        public static string OutcomeFlow(string endNodeId)
        {
            return endNodeId + OutcomeFlowSuffix;
        }

        public static string OutcomeValue(string endNodeId)
        {
            return endNodeId + OutcomeValueSuffix;
        }

        /// <summary>
        /// Порт исхода -> Id End-ноды целевого графа. false - это не порт исхода (например "любой исход").
        /// </summary>
        public static bool TryGetOutcomeEndNodeId(string portId, out string endNodeId)
        {
            endNodeId = null;

            if (string.IsNullOrEmpty(portId))
            {
                return false;
            }

            if (portId.EndsWith(OutcomeFlowSuffix))
            {
                endNodeId = portId.Substring(0, portId.Length - OutcomeFlowSuffix.Length);
            }
            else if (portId.EndsWith(OutcomeValueSuffix))
            {
                endNodeId = portId.Substring(0, portId.Length - OutcomeValueSuffix.Length);
            }

            return !string.IsNullOrEmpty(endNodeId);
        }
    }

    /// <summary>
    /// Маркерный тип для flow-портов. Используется только как "тип порта"
    /// в GraphView, чтобы flow нельзя было соединить с булевым портом.
    /// </summary>
    public sealed class GBSFlow
    {
    }
}


