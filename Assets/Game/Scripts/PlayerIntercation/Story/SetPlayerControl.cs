using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using GBS;
using GBS.Steps;
using UnityEngine;
using UnityEngine.Scripting.APIUpdating;

namespace Game.Scripts.InputController.Story
{
    /// <summary>
    /// Включает/выключает управление игрока (все IPlayerControlHandle на сцене).
    /// </summary>
    [Serializable, GBSMenu("Player/Set Player Control"), MovedFrom(false, "GBS.Steps")]
    public class SetPlayerControl : GBSAction
    {
        [SerializeField] private bool m_IsEnabled = true;

        public SetPlayerControl()
        {
        }

        public SetPlayerControl(bool isEnabled)
        {
            m_IsEnabled = isEnabled;
        }

        public override UniTask ExecuteAsync(StoryContext context, CancellationToken token)
        {
            var handles = context.ResolveAll<IPlayerControlHandle>();

            for (int i = 0; i < handles.Count; i++)
            {
                handles[i]?.SetControlEnabled(m_IsEnabled);
            }

            return UniTask.CompletedTask;
        }
    }
}
