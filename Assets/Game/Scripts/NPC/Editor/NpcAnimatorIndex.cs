using System.Collections.Generic;
using UnityEditor.Animations;
using UnityEngine;

namespace Game.Scripts.NPC.Editor
{
    /// <summary>
    /// Имена, которые бот может сыграть в аниматоре: триггеры и состояния слоя 0 (как NpcAnimatorDriver.TrySetTrigger).
    /// Собирается один раз, когда открыт инспектор профиля.
    /// </summary>
    internal sealed class NpcAnimatorIndex
    {
        private readonly Dictionary<string, AnimatorState> m_States = new();
        private readonly HashSet<string> m_Triggers = new();

        public NpcAnimatorIndex(RuntimeAnimatorController controller)
        {
            while (controller is AnimatorOverrideController overrides)
            {
                controller = overrides.runtimeAnimatorController;
            }

            if (controller is not AnimatorController animator)
            {
                return;
            }

            foreach (var parameter in animator.parameters)
            {
                if (parameter.type == AnimatorControllerParameterType.Trigger)
                {
                    m_Triggers.Add(parameter.name);
                }
            }

            if (animator.layers.Length > 0)
            {
                AddStates(animator.layers[0].stateMachine);
            }
        }

        public bool CanPlay(string name)
        {
            return m_Triggers.Contains(name) || m_States.ContainsKey(name);
        }

        public bool TryGetState(string name, out AnimatorState state)
        {
            return m_States.TryGetValue(name, out state);
        }

        private void AddStates(AnimatorStateMachine machine)
        {
            foreach (var child in machine.states)
            {
                m_States[child.state.name] = child.state;
            }

            foreach (var child in machine.stateMachines)
            {
                AddStates(child.stateMachine);
            }
        }
    }
}
