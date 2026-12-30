using Game.Scripts.InteractionObjects.Controllers;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.PlayerHands.View
{
    /// <summary>
    /// Руки на предмете, который двигают удержанием E (<see cref="InteractionHold"/>): стеллаж, вентиль, рукоять. Держатся,
    /// пока держат E, чем больше сделано - тем сильнее дрожат от усилия. Отпустили - сразу уходят.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(134)]
    public class HandsOnHoldView : HandsOnObjectView
    {
        [SerializeField] private InteractionHold m_Hold;

        [Header("Усилие")]
        [Tooltip("Дрожь рук в начале и в конце действия, 0..1.")]
        [SerializeField] private Vector2 m_Effort = new(0.25f, 0.5f);
        [Tooltip("Действие выполнено - ладони срываются с предмета вперёд (стеллаж упал из-под рук). Выключено - руки " +
                 "просто отпускают.")]
        [SerializeField] private bool m_IsSlippingWhenDone;

        private readonly CompositeDisposable m_Disposables = new();

        private void Start()
        {
            if (m_Hold == null)
            {
                Debug.LogWarning($"[{nameof(HandsOnHoldView)}] {name}: не назначено действие.", this);
                return;
            }

            m_Hold.IsHolding
                .Skip(1)
                .Subscribe(OnHoldingChanged)
                .AddTo(m_Disposables);

            m_Hold.HoldProgress
                .Subscribe(SetEffort)
                .AddTo(m_Disposables);
        }

        private void OnHoldingChanged(bool isHolding)
        {
            if (isHolding)
            {
                TakeHands();
                return;
            }

            // Действие выполнено - прогресс уже полный.
            ReleaseHands(m_IsSlippingWhenDone && m_Hold.HoldProgress.CurrentValue >= 1f);
        }

        private void SetEffort(float progress)
        {
            if (Grasp != null)
            {
                Grasp.Effort = Mathf.Lerp(m_Effort.x, m_Effort.y, progress);
            }
        }

        protected override void OnDestroy()
        {
            m_Disposables.Dispose();
            base.OnDestroy();
        }
    }
}