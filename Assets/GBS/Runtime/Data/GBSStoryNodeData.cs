using System;
using System.Collections.Generic;
using GBS.Steps;
using UnityEngine;
using UnityEngine.Scripting.APIUpdating;

namespace GBS.Data
{
    /// <summary>
    /// Переход из сюжетной ноды: имя + условие (хранится прямо в графе). Пустое условие -
    /// переход срабатывает сразу. Сюжет уходит по ребру, выходящему из порта этого перехода.
    /// </summary>
    [Serializable]
    public class GBSBranchData
    {
        [SerializeField] private string m_Id;
        [SerializeField] private string m_BranchName;
        [SerializeReference] private GBSCondition m_InlineCondition;

        public string Id
        {
            get => m_Id;
            set => m_Id = value;
        }

        public string BranchName
        {
            get => m_BranchName;
            set => m_BranchName = value;
        }

        public GBSCondition InlineCondition
        {
            get => m_InlineCondition;
            set => m_InlineCondition = value;
        }

        /// <summary>
        /// Условие для рантайма: встроенное, иначе null (переход сразу).
        /// </summary>
        public GBSCondition GetCondition()
        {
            return m_InlineCondition;
        }
    }

    /// <summary>
    /// Сюжетная нода: действия при входе (выполняются по очереди с ожиданием) и переходы.
    /// Действия и условия хранятся прямо в графе ([SerializeReference]) - без SO-ассета на каждое.
    /// </summary>
    [Serializable, MovedFrom(false, "GBS.Data", "Assembly-CSharp")]
    public class GBSStoryNodeData : GBSNodeData
    {
        [SerializeReference] private List<GBSAction> m_Actions = new List<GBSAction>();
        [SerializeField] private List<GBSBranchData> m_Branches = new List<GBSBranchData>();

        public List<GBSAction> Actions
        {
            get => m_Actions ??= new List<GBSAction>();
            set => m_Actions = value;
        }

        public List<GBSBranchData> Branches
        {
            get => m_Branches ??= new List<GBSBranchData>();
            set => m_Branches = value;
        }

        /// <summary>
        /// Действия для рантайма.
        /// </summary>
        public IReadOnlyList<GBSAction> GetActions()
        {
            return Actions;
        }

        public override GBSNodeType NodeType => GBSNodeType.Story;
    }
}
