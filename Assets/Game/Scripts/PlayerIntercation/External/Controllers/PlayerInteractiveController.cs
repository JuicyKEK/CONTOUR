using System;
using System.Collections.Generic;
using Game.Scripts.Inventory;
using Game.Scripts.Player.Runtime.Interfaces;
using Game.Scripts.Player.View;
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
    /// после нажатия, пока E держат и игрок рядом (объект может уйти из прицела), каждый кадр вызывает HoldTick, а потом
    /// HoldEnd; поворот головы на это время ограничен углами объекта (<see cref="IPlayerYawLimit"/>). Что сейчас держат
    /// и сколько сделано - <see cref="IPlayerHoldState"/>, наведён ли прицел на объект - <see cref="IPlayerAimState"/> (на
    /// это подписаны виды игрока).
    ///
    /// Луч на 2 м стоит единицы микросекунд, поэтому его пускают постоянно, без предварительного
    /// триггера вокруг игрока: триггер не дешевле (физика обрабатывает все коллайдеры, пересекающие
    /// сферу), а OnTriggerExit не приходит для объектов, выключенных внутри сферы (подобранные кассеты,
    /// очищенные аномалии) - из-за этого счётчик объектов "залипал" и луч всё равно пускался всегда.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(110)]
    public class PlayerInteractiveController : MonoBehaviour, ISequence, IUpdateSequence, IPlayerControlHandle, IPlayerHoldState, IPlayerAimState,
        IPlayerInteractor
    {
        [Inject] private IInputActions m_InputActions;
        [Inject] private PlayerInteractiveView m_PlayerInteractiveView;
        [Inject] private IPlayerYawLimit m_YawLimit;

        [SerializeField] private Camera m_Camera;
        [SerializeField] private float m_RaycastDistance = 1.5f;

        [Tooltip("Начатое удержание E не прерывается, даже если объект ушёл из прицела, пока он не дальше дальности " +
                 "луча плюс этот запас, м (отошёл дальше - удержание закончилось).")]
        [SerializeField, Min(0f)] private float m_HoldReachMargin = 0.4f;

        private IInteraction m_CurrentInteractable;
        private IHoldInteraction m_HoldInteraction;
        private Collider m_HoldCollider;
        private IDisposable m_HoldProgressSubscription;
        private bool m_IsControlEnabled = true;
        private readonly List<IInteractionInterceptor> m_Interceptors = new();
        private readonly ReactiveProperty<bool> m_IsAimingAtInteractable = new(false);
        private readonly ReactiveProperty<IInteraction> m_AimTarget = new();
        private readonly ReactiveProperty<bool> m_IsAimingAtHold = new(false);
        private readonly ReactiveProperty<bool> m_IsHolding = new(false);
        private readonly ReactiveProperty<float> m_HoldProgress = new(0f);

        public ReadOnlyReactiveProperty<bool> IsAimingAtInteractable => m_IsAimingAtInteractable;
        public ReadOnlyReactiveProperty<IInteraction> AimTarget => m_AimTarget;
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
                m_IsAimingAtInteractable.Value = false;
                m_AimTarget.Value = null;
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
            m_IsAimingAtInteractable.Value = m_CurrentInteractable != null;
            m_AimTarget.Value = m_CurrentInteractable;
            m_PlayerInteractiveView.ShowInteractiveImage(m_CurrentInteractable != null);
        }

        private void TryInteraction()
        {
            if (!m_IsControlEnabled || m_CurrentInteractable == null)
            {
                return;
            }

            var interactable = m_CurrentInteractable;

            if (RunInteraction(interactable))
            {
                StartHold(interactable);
            }
        }

        /// <summary>
        /// Взаимодействие с объектом тем же путём, что по кнопке E, но без прицела (<see cref="IPlayerInteractor"/>):
        /// предмет из рук монстра после анимации - сразу окно подбора.
        /// </summary>
        public void InteractWith(IInteraction interactable)
        {
            RunInteraction(interactable);
        }

        /// <summary>
        /// Объект может перехватить взаимодействие и показать что-то сам (осмотр предмета при первом подборе -
        /// InspectOnFirstPickup), тогда взаимодействие выполнится, когда он закончит. Первый перехвативший забирает
        /// взаимодействие. true - выполнено сразу, false - перехвачено.
        /// </summary>
        private bool RunInteraction(IInteraction interactable)
        {
            if (interactable is Component component && component != null)
            {
                component.GetComponents(m_Interceptors);

                foreach (var interceptor in m_Interceptors)
                {
                    if (interceptor.TryIntercept(() => Interact(interactable)))
                    {
                        return false;
                    }
                }
            }

            Interact(interactable);
            return true;
        }

        /// <summary>
        /// Нажали E на объекте, с которым взаимодействуют удержанием: пока E держат и игрок рядом, объект получает
        /// HoldTick, а повернуться можно только на его углы. Уже выполненное действие заново не начинается.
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
            m_YawLimit?.SetYawLimit(hold.LookLimitLeft, hold.LookLimitRight);
            m_IsHolding.Value = true;
        }

        private void UpdateHold()
        {
            if (m_HoldInteraction == null)
            {
                return;
            }

            // Отошёл - удержание закончилось, даже если E ещё держат. Объект просто ушёл из прицела - продолжается.
            if (!IsHoldTargetInReach())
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
        /// Объект удержания ещё рядом: луч на нём или объект не дальше дальности луча плюс запас (куда смотрят - неважно).
        /// </summary>
        private bool IsHoldTargetInReach()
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
            return (m_HoldCollider.ClosestPoint(eye) - eye).magnitude <= m_RaycastDistance + m_HoldReachMargin;
        }

        private void EndHold()
        {
            var hold = m_HoldInteraction;
            m_HoldInteraction = null;
            m_HoldCollider = null;
            m_HoldProgressSubscription?.Dispose();
            m_HoldProgressSubscription = null;
            m_YawLimit?.ClearYawLimit();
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
            m_IsAimingAtInteractable.Dispose();
            m_AimTarget.Dispose();
            m_IsAimingAtHold.Dispose();
            m_IsHolding.Dispose();
            m_HoldProgress.Dispose();
        }
    }
}