using System;
using System.Collections.Generic;
using Game.Scripts.Inventory;
using Game.Scripts.Player.Runtime.Interfaces;
using Game.Scripts.Player.View;
using Game.Scripts.Story;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.InputController
{
    /// <summary>
    /// Взаимодействие игрока с объектами: каждый кадр пускает короткий луч из камеры и, если он попал
    /// в коллайдер с <see cref="IInteraction"/>, показывает значок взаимодействия и разрешает
    /// взаимодействие по кнопке E. После Interact оповещает <see cref="IInteractionListener"/> на том же
    /// объекте (например StorySignalInteract - сигнал сюжету). Если на объекте есть <see cref="IHoldInteraction"/>,
    /// после нажатия, пока E держат и объект перед игроком, каждый кадр вызывает HoldTick, а потом HoldEnd; что сейчас
    /// держат и сколько сделано - <see cref="IPlayerHoldState"/> (на это подписаны виды игрока).
    ///
    /// Луч на 2 м стоит единицы микросекунд, поэтому его пускают постоянно, без предварительного
    /// триггера вокруг игрока: триггер не дешевле (физика обрабатывает все коллайдеры, пересекающие
    /// сферу), а OnTriggerExit не приходит для объектов, выключенных внутри сферы (подобранные кассеты,
    /// очищенные аномалии) - из-за этого счётчик объектов "залипал" и луч всё равно пускался всегда.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(110)]
    public class PlayerInteractiveController : MonoBehaviour, ISequence, IUpdateSequence, IPlayerControlHandle, IPlayerHoldState
    {
        [Inject] private IInputActions m_InputActions;
        [Inject] private PlayerInteractiveView m_PlayerInteractiveView;

        [SerializeField] private Camera m_Camera;
        [SerializeField] private float m_RaycastDistance = 1.3f;

        [Tooltip("Начатое удержание E не прерывается, пока объект не дальше дальности луча плюс этот запас, м...")]
        [SerializeField, Min(0f)] private float m_HoldReachMargin = 0.4f;

        [Tooltip("...и не дальше этого угла от центра взгляда, градусы: пока держат E, объект может повернуть камеру " +
                 "(своим видом через IPlayerCameraOffset), и луч соскальзывает с объекта.")]
        [SerializeField, Range(0f, 90f)] private float m_HoldViewAngle = 35f;

        private IInteraction m_CurrentInteractable;
        private IHoldInteraction m_HoldInteraction;
        private Collider m_HoldCollider;
        private IDisposable m_HoldProgressSubscription;
        private bool m_IsControlEnabled = true;
        private readonly List<IInteractionInterceptor> m_Interceptors = new();
        private readonly ReactiveProperty<bool> m_IsAimingAtHold = new(false);
        private readonly ReactiveProperty<bool> m_IsHolding = new(false);
        private readonly ReactiveProperty<float> m_HoldProgress = new(0f);

        public ReadOnlyReactiveProperty<bool> IsAimingAtHold => m_IsAimingAtHold;
        public ReadOnlyReactiveProperty<bool> IsHolding => m_IsHolding;
        public ReadOnlyReactiveProperty<float> HoldProgress => m_HoldProgress;

        public void MethodInit()
        {

        }

        public void MethodStart()
        {
            m_InputActions.AddPressingButtonEAction(TryInteraction);
            m_InputActions.AddReleasingButtonEAction(EndHold);
        }

        public void SetControlEnabled(bool isEnabled)
        {
            m_IsControlEnabled = isEnabled;

            if (!m_IsControlEnabled)
            {
                EndHold();
                m_CurrentInteractable = null;
                m_IsAimingAtHold.Value = false;
                m_PlayerInteractiveView.ShowInteractiveImage(false);
            }
        }

        public void CustomUpdate()
        {
            if (!m_IsControlEnabled)
            {
                return;
            }

            Ray ray = m_Camera.ScreenPointToRay(Input.mousePosition);
            IInteraction interactable = null;

            if (Physics.Raycast(ray, out var hit, m_RaycastDistance))
            {
                hit.collider.TryGetComponent(out interactable);
            }

            SetCurrentInteractable(interactable);
            UpdateHold();

            // Действие на объекте могло выполниться, пока на него смотрят, - тогда подсказка больше не нужна.
            m_IsAimingAtHold.Value = m_CurrentInteractable is IHoldInteraction hold && hold.HoldProgress.CurrentValue < 1f;
        }

        private void SetCurrentInteractable(IInteraction interactable)
        {
            if (interactable == m_CurrentInteractable)
            {
                return;
            }

            m_CurrentInteractable = interactable;
            m_PlayerInteractiveView.ShowInteractiveImage(m_CurrentInteractable != null);
        }

        private void TryInteraction()
        {
            if (!m_IsControlEnabled || m_CurrentInteractable == null)
            {
                return;
            }

            var interactable = m_CurrentInteractable;

            // Объект может перехватить взаимодействие и показать что-то сам (осмотр предмета при первом подборе -
            // InspectOnFirstPickup), тогда взаимодействие выполнится, когда он закончит. Первый перехвативший забирает
            // взаимодействие.
            if (interactable is Component component && component != null)
            {
                component.GetComponents(m_Interceptors);

                foreach (var interceptor in m_Interceptors)
                {
                    if (interceptor.TryIntercept(() => Interact(interactable)))
                    {
                        return;
                    }
                }
            }

            Interact(interactable);
            StartHold(interactable);
        }

        /// <summary>
        /// Нажали E на объекте, с которым взаимодействуют удержанием: пока E держат и объект перед игроком, он получает
        /// HoldTick. Уже выполненное действие заново не начинается.
        /// </summary>
        private void StartHold(IInteraction interactable)
        {
            EndHold();

            if (interactable is not IHoldInteraction hold || hold is not Component component || hold.HoldProgress.CurrentValue >= 1f)
            {
                return;
            }

            m_HoldInteraction = hold;
            m_HoldCollider = component.GetComponent<Collider>();
            m_HoldProgressSubscription = hold.HoldProgress.Subscribe(progress => m_HoldProgress.Value = progress);
            m_IsHolding.Value = true;
        }

        private void UpdateHold()
        {
            if (m_HoldInteraction == null)
            {
                return;
            }

            // Отвернулся или отошёл - удержание закончилось, даже если E ещё держат.
            if (!IsHoldTargetInFront())
            {
                EndHold();
                return;
            }

            m_HoldInteraction.HoldTick(Time.deltaTime);

            // Действие выполнено - удержание закончилось само.
            if (m_HoldInteraction.HoldProgress.CurrentValue >= 1f)
            {
                EndHold();
            }
        }

        /// <summary>
        /// Объект удержания ещё перед игроком: луч на нём или объект в пределах досягаемости и почти по центру взгляда.
        /// </summary>
        private bool IsHoldTargetInFront()
        {
            if (ReferenceEquals(m_HoldInteraction, m_CurrentInteractable))
            {
                return true;
            }

            if (m_HoldCollider == null || !m_HoldCollider.enabled)
            {
                return false;
            }

            Vector3 eye = m_Camera.transform.position;
            Vector3 toTarget = m_HoldCollider.ClosestPoint(eye) - eye;

            if (toTarget.magnitude > m_RaycastDistance + m_HoldReachMargin)
            {
                return false;
            }

            return toTarget.sqrMagnitude < 0.0001f || Vector3.Angle(m_Camera.transform.forward, toTarget) <= m_HoldViewAngle;
        }

        private void EndHold()
        {
            var hold = m_HoldInteraction;
            m_HoldInteraction = null;
            m_HoldCollider = null;
            m_HoldProgressSubscription?.Dispose();
            m_HoldProgressSubscription = null;
            m_IsHolding.Value = false;

            // Объект могли удалить (выгрузка сцены) - сообщать некому.
            if (hold == null || (hold is Component component && component == null))
            {
                return;
            }

            hold.HoldEnd();
        }

        private static void Interact(IInteraction interactable)
        {
            // Пока шёл перехват, объект могли удалить (выгрузка сцены).
            if (interactable == null || (interactable is Component component && component == null))
            {
                return;
            }

            interactable.Interact();
            NotifyListeners(interactable);
        }

        /// <summary>
        /// Слушатели взаимодействия (IInteractionListener) на том же объекте, что и IInteraction.
        /// </summary>
        private static void NotifyListeners(IInteraction interactable)
        {
            if (interactable is not Component component || component == null)
            {
                return;
            }

            if (component.TryGetComponent(out IInteractionListener interaction))
            {
                interaction.OnInteracted(interactable);
            }
            
            // // Слушателей может быть несколько (например, StorySignalInteract с сигналом и с флагом).
            // foreach (var listener in component.GetComponents<IInteractionListener>())
            // {
            //     listener.OnInteracted(interactable);
            // }
        }

        private void OnDestroy()
        {
            m_HoldProgressSubscription?.Dispose();
            m_IsAimingAtHold.Dispose();
            m_IsHolding.Dispose();
            m_HoldProgress.Dispose();
        }
    }
}