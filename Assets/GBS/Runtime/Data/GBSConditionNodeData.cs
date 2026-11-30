using System;
using GBS.Steps;
using UnityEngine;
using UnityEngine.Scripting.APIUpdating;

namespace GBS.Data
{
    /// <summary>
    /// Превращает ожидание условия в булев сигнал, который можно скормить нодам булевой алгебры
    /// или Start-ноде. Значение "защёлкивается": сработав один раз, условие остаётся истинным.
    /// </summary>
    [Serializable, MovedFrom(false, "GBS.Data", "Assembly-CSharp")]
    public class GBSConditionNodeData : GBSNodeData
    {
        [SerializeReference] private GBSCondition m_InlineCondition;

        public GBSCondition InlineCondition
        {
            get => m_InlineCondition;
            set => m_InlineCondition = value;
        }

        public GBSCondition GetCondition()
        {
            return m_InlineCondition;
        }

        public override GBSNodeType NodeType => GBSNodeType.Condition;
    }
}
