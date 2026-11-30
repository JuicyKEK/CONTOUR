using System;
using System.Collections.Generic;
using GBS.Steps;
using UnityEngine;
using UnityEngine.Scripting.APIUpdating;

namespace GBS.Data
{
    /// <summary>
    /// Финальная нода. Как только сюжет доходит до неё, выполняются её действия и граф
    /// считается завершённым (это состояние видно другим графам через ноду "Graph Completed").
    /// End-нод в графе может быть несколько: ключ исхода говорит, каким итогом граф закончился.
    /// </summary>
    [Serializable, MovedFrom(false, "GBS.Data", "Assembly-CSharp")]
    public class GBSEndNodeData : GBSNodeData
    {
        [Tooltip("Ключ исхода графа, если сюжет закончился на этой ноде. Пусто - исход без имени.")]
        [SerializeField, StoryKey(StoryKeyKind.Outcome)] private string m_OutcomeKey;

        [SerializeReference] private List<GBSAction> m_OnCompleteActions = new List<GBSAction>();

        public string OutcomeKey
        {
            get => m_OutcomeKey ?? string.Empty;
            set => m_OutcomeKey = value;
        }

        public List<GBSAction> OnCompleteActions
        {
            get => m_OnCompleteActions ??= new List<GBSAction>();
            set => m_OnCompleteActions = value;
        }

        public IReadOnlyList<GBSAction> GetActions()
        {
            return OnCompleteActions;
        }

        public override GBSNodeType NodeType => GBSNodeType.End;
    }
}
