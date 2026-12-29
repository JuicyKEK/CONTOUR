using System;
using Game.Scripts.Contracts;
using Game.Scripts.InteractionObjects.Interfaces;
using Game.Scripts.Workshop.Controllers;
using GBS;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.Workshop.Story
{
    /// <summary>
    /// Дверь, которую первый раз открывают только изнутри (лестница - хаб). Игрок толкнул запертую дверь с внутренней стороны -
    /// поднимается сигнал; граф отвечает флагом, которого ждёт <see cref="LoadingDoor"/>, и дверь тут же открывается этим же
    /// нажатием. С другой стороны она отвечает, как любая запертая.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(140)]
    public class DoorInsideSignal : MonoBehaviour, ISequence
    {
        [SerializeField] private InteractionDoor m_Door;
        [SerializeField] private LoadingDoor m_LoadingDoor;
        [Tooltip("Точка с внутренней стороны двери: игрок с той же стороны, что она, - внутри.")]
        [SerializeField] private Transform m_Inside;
        [SerializeField, StoryKey(StoryKeyKind.Signal)] private string m_PushedSignal;

        // В сцене без ядра игры сюжета нет.
        [Inject(IsOptional = true)] private IStoryState m_State;
        [Inject(IsOptional = true)] private IPlayerLocator m_PlayerLocator;

        private IDisposable m_Subscription;

        public void MethodInit()
        {
        }

        public void MethodStart()
        {
            m_Subscription = m_Door.IsTryingOpenLockedDoor
                .Where(_ => m_Door.LastOpener.CurrentValue == DoorOpenerKind.Human && IsPlayerInside())
                .Subscribe(_ => Push());
        }

        private void Push()
        {
            m_State?.RaiseSignal(m_PushedSignal);
            m_LoadingDoor.Refresh();

            if (!m_Door.IsLocked.CurrentValue)
            {
                m_Door.Interact();
            }
        }

        private bool IsPlayerInside()
        {
            var player = m_PlayerLocator?.PlayerTransform;

            if (player == null)
            {
                return false;
            }

            // Плоскость двери - через её петли, поперёк направления на внутреннюю точку.
            var inward = m_Inside.forward;
            float insideSide = Vector3.Dot(m_Inside.position - m_Door.transform.position, inward);
            float playerSide = Vector3.Dot(player.position - m_Door.transform.position, inward);
            return insideSide * playerSide > 0f;
        }

        private void OnDestroy()
        {
            m_Subscription?.Dispose();
        }
    }
}
