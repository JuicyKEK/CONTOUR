using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using GBS.Data;
using GBS.Runtime;
using UnityEngine;

namespace GBS.Steps
{
    /// <summary>
    /// Выполнено, когда указанный граф завершён с нужным исходом (ключом End-ноды). Граф может быть любым:
    /// пройденным давно, на другой сцене или в прошлой игровой сессии - прогресс графов общий и сохраняется.
    /// </summary>
    [Serializable, GBSMenu("Story State/Graph Outcome Is")]
    public class GraphOutcomeIs : GBSCondition
    {
        [Tooltip("Граф, исход которого проверяется.")]
        [SerializeField] private GBSGraphSO m_Graph;

        [Tooltip("Ключ исхода (ключ End-ноды этого графа). Пусто - любой исход: граф просто завершён.")]
        [SerializeField, StoryKey(StoryKeyKind.Outcome)] private string m_Outcome;

        public GraphOutcomeIs()
        {
        }

        public GraphOutcomeIs(GBSGraphSO graph, string outcome)
        {
            m_Graph = graph;
            m_Outcome = outcome;
        }

        public override UniTask WaitAsync(GBSConditionContext context, CancellationToken token)
        {
            var progress = context.Progress ?? context.Story?.Resolve<IGBSGraphProgressProvider>();

            if (m_Graph == null || progress == null)
            {
                Debug.LogWarning("[GBS] Graph Outcome Is: не задан граф или нет прогресса графов (GBSStarter) - условие не выполнится.");
                return UniTask.Never(token);
            }

            bool IsMet()
            {
                return progress.TryGetGraphOutcome(m_Graph, out var outcome)
                       && (string.IsNullOrEmpty(m_Outcome) || outcome == m_Outcome);
            }

            return IsMet() ? UniTask.CompletedTask : UniTask.WaitUntil(IsMet, PlayerLoopTiming.Update, token);
        }
    }
}
