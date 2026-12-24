using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.Scripting.APIUpdating;

namespace GBS.Steps
{
    /// <summary>
    /// Выполняется, когда выполнены ВСЕ вложенные условия.
    /// </summary>
    [Serializable, GBSMenu("Logic/All Of"), MovedFrom(false, "GBS.Steps", "Assembly-CSharp")]
    public class AllOf : GBSCondition, IGBSFastForward
    {
        [SerializeReference] private List<GBSCondition> m_Conditions = new();

        public AllOf()
        {
        }

        public AllOf(List<GBSCondition> conditions)
        {
            m_Conditions = conditions ?? new List<GBSCondition>();
        }

        public override UniTask WaitAsync(GBSConditionContext context, CancellationToken token)
        {
            var tasks = new List<UniTask>(m_Conditions.Count);

            foreach (var condition in m_Conditions)
            {
                if (condition != null)
                {
                    tasks.Add(condition.WaitAsync(context, token));
                }
            }

            return tasks.Count == 0 ? UniTask.CompletedTask : UniTask.WhenAll(tasks);
        }

        public void FastForward(IStoryState state)
        {
            foreach (var condition in m_Conditions)
            {
                (condition as IGBSFastForward)?.FastForward(state);
            }
        }
    }

    /// <summary>
    /// Выполняется, как только выполнено ЛЮБОЕ из вложенных условий (остальные отменяются).
    /// </summary>
    [Serializable, GBSMenu("Logic/Any Of"), MovedFrom(false, "GBS.Steps", "Assembly-CSharp")]
    public class AnyOf : GBSCondition, IGBSFastForward
    {
        [SerializeReference] private List<GBSCondition> m_Conditions = new();

        public AnyOf()
        {
        }

        public AnyOf(List<GBSCondition> conditions)
        {
            m_Conditions = conditions ?? new List<GBSCondition>();
        }

        public override async UniTask WaitAsync(GBSConditionContext context, CancellationToken token)
        {
            using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(token);
            var tasks = new List<UniTask>(m_Conditions.Count);

            foreach (var condition in m_Conditions)
            {
                if (condition != null)
                {
                    tasks.Add(condition.WaitAsync(context, linkedCts.Token));
                }
            }

            if (tasks.Count == 0)
            {
                return;
            }

            await UniTask.WhenAny(tasks.ToArray());
            linkedCts.Cancel();
        }

        // Какое из условий сработало у игрока, не узнать, и спросить у вложенного "ты уже выполнено?" нечем. Берётся первое,
        // от которого зависит состояние сюжета: если оно уже выполнено, то само ничего не изменит (кроме сигнала "после
        // входа в ноду" - он поднимается всегда).
        public void FastForward(IStoryState state)
        {
            foreach (var condition in m_Conditions)
            {
                if (condition is IGBSFastForward step)
                {
                    step.FastForward(state);
                    return;
                }
            }
        }
    }
}
