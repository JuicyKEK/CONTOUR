using Game.Scripts.NPC.Runtime.Controllers;
using Game.Scripts.NPC.Runtime.Core;
using Game.Scripts.NPC.Runtime.Interfaces;
using R3;
using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.Common.Controllers
{
    /// <summary>
    /// Модуль поведения отдельного монстра - на одном объекте с NpcController: регистрирует свои состояния (подменяет
    /// стандартные с тем же Id - INpcStateProvider) и отдаёт вьюхам состояние бота (State). Наследник - поведение
    /// конкретного монстра (HoleFaceBehaviour) с его настройками и командами для режиссёра сцены.
    /// </summary>
    [RequireComponent(typeof(NpcController))]
    public abstract class NpcBehaviourModule : MonoBehaviour, INpcStateProvider
    {
        private readonly ReactiveProperty<NpcStateId> m_State = new(NpcStateId.Idle);
        private NpcController m_Npc;

        public NpcController Npc => m_Npc != null ? m_Npc : m_Npc = GetComponent<NpcController>();

        /// <summary>Текущее состояние бота (для вьюх: голова, звуки).</summary>
        public ReadOnlyReactiveProperty<NpcStateId> State => m_State;

        /// <summary>Рабочий стол бота - после регистрации состояний (старт бота).</summary>
        protected NpcBlackboard Blackboard { get; private set; }

        public void RegisterStates(NpcStateMachine stateMachine, NpcBlackboard blackboard)
        {
            Blackboard = blackboard;
            Npc.StateChanged -= OnStateChanged;
            Npc.StateChanged += OnStateChanged;
            RegisterOwnStates(stateMachine, blackboard);
        }

        /// <summary>Свои состояния монстра (вызывается при старте бота, после стандартных).</summary>
        protected abstract void RegisterOwnStates(NpcStateMachine stateMachine, NpcBlackboard blackboard);

        protected virtual void OnDestroy()
        {
            if (m_Npc != null)
            {
                m_Npc.StateChanged -= OnStateChanged;
            }

            m_State.Dispose();
        }

        private void OnStateChanged(NpcStateId from, NpcStateId to)
        {
            m_State.Value = to;
        }
    }
}
