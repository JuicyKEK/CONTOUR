using DG.Tweening;
using Game.Scripts.Player.Runtime.Interfaces;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Scripts.Player.View
{
    /// <summary>
    /// Кольцо вокруг точки прицела для объектов с удержанием E (IPlayerHoldState). Прицел на таком объекте - кольцо
    /// видно едва-едва и целиком (подсказка: здесь нужно держать E). Держат E - кольцо видно обычно и заполняется по
    /// кругу по мере того, как действие делается. Отвернулись или действие выполнено - кольцо гаснет.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(115)]
    public class PlayerHoldRingView : MonoBehaviour, ISequence
    {
        [Inject] private IPlayerHoldState m_HoldState;

        [Tooltip("Кольцо целиком (подложка и заполнение).")]
        [SerializeField] private GameObject m_Ring;

        [Tooltip("Прозрачность кольца целиком (CanvasGroup на m_Ring).")]
        [SerializeField] private CanvasGroup m_RingGroup;

        [Tooltip("Заполняемая часть кольца: Image типа Filled, Radial 360.")]
        [SerializeField] private Image m_Fill;

        [Tooltip("Непрозрачность кольца-подсказки, пока на объект с удержанием только смотрят (1 - как при удержании).")]
        [SerializeField, Range(0f, 1f)] private float m_HintAlpha = 0.25f;

        [Tooltip("За сколько секунд кольцо проявляется, гаснет или меняет прозрачность.")]
        [SerializeField, Min(0f)] private float m_FadeDuration = 0.12f;

        private readonly CompositeDisposable m_Disposables = new();
        private Tween m_FadeTween;

        public void MethodInit()
        {
            m_RingGroup.alpha = 0f;
            m_Ring.SetActive(false);

            m_HoldState.IsAimingAtHold
                .Subscribe(_ => Refresh())
                .AddTo(m_Disposables);

            m_HoldState.IsHolding
                .Subscribe(_ => Refresh())
                .AddTo(m_Disposables);

            m_HoldState.HoldProgress
                .Subscribe(_ => RefreshFill())
                .AddTo(m_Disposables);
        }

        public void MethodStart()
        {
        }

        private void Refresh()
        {
            bool isHolding = m_HoldState.IsHolding.CurrentValue;
            bool isVisible = isHolding || m_HoldState.IsAimingAtHold.CurrentValue;
            float alpha = isHolding ? 1f : isVisible ? m_HintAlpha : 0f;

            RefreshFill();
            m_FadeTween?.Kill();

            if (isVisible)
            {
                m_Ring.SetActive(true);
            }

            m_FadeTween = m_RingGroup
                .DOFade(alpha, m_FadeDuration)
                .OnComplete(() =>
                {
                    if (!isVisible)
                    {
                        m_Ring.SetActive(false);
                    }
                });
        }

        // Подсказка - кольцо целиком; при удержании - заполнено по прогрессу. Целое кольцо-подсказка почти такое же
        // прозрачное, как подложка, поэтому при нажатии E кольцо не мигает, а начинает заполняться.
        private void RefreshFill()
        {
            m_Fill.fillAmount = m_HoldState.IsHolding.CurrentValue ? m_HoldState.HoldProgress.CurrentValue : 1f;
        }

        private void OnDestroy()
        {
            m_FadeTween?.Kill();
            m_Disposables.Dispose();
        }
    }
}
