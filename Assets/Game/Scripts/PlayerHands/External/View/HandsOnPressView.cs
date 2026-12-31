using System;
using DG.Tweening;
using Game.Scripts.InputController;
using Game.Scripts.PlayerHands.Runtime.Data;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.PlayerHands.View
{
    /// <summary>
    /// Рука на предмете, который срабатывает от нажатия E: рычаг, рубильник, кнопка, щеколда, ручка. Нажали - рука тянется,
    /// и предмет срабатывает, когда она дошла, поэтому вид стоит на том же объекте, что и взаимодействие. Нажатие не
    /// теряется: руку заняло другое или нажали ещё раз - предмет срабатывает сразу. Рук нет - тоже.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(134)]
    public class HandsOnPressView : HandsOnObjectView, IInteractionInterceptor
    {
        [Tooltip("Сколько секунд рука остаётся на предмете после нажатия: пока рычаг идёт до упора.")]
        [SerializeField, Min(0f)] private float m_StayTime = 0.5f;

        private readonly CompositeDisposable m_Disposables = new();
        private Action m_Pending;
        private Tween m_Stay;

        protected override void Bind()
        {
            Grasp.Phase
                .Skip(1)
                .Where(phase => phase != HandsGraspPhase.Reaching)
                .Subscribe(_ => Press())
                .AddTo(m_Disposables);
        }

        public bool TryIntercept(Action proceed)
        {
            // Прошлое нажатие ещё ждёт руку - сначала оно.
            Press();
            m_Stay?.Kill();

            if (Grasp != null && Grasp.Phase.CurrentValue == HandsGraspPhase.Touching)
            {
                Stay();
                return false;
            }

            if (!TakeHands())
            {
                return false;
            }

            m_Pending = proceed;
            return true;
        }

        private void Press()
        {
            if (m_Pending == null)
            {
                return;
            }

            var proceed = m_Pending;
            m_Pending = null;
            Stay();
            proceed();
        }

        private void Stay()
        {
            m_Stay?.Kill();
            m_Stay = DOVirtual.DelayedCall(m_StayTime, () => ReleaseHands(), false);
        }

        protected override void OnDisable()
        {
            // Предмет выключили или сцену выгружают - срабатывать уже нечему.
            m_Pending = null;
            m_Stay?.Kill();
            base.OnDisable();
        }

        protected override void OnDestroy()
        {
            m_Disposables.Dispose();
            base.OnDestroy();
        }
    }
}