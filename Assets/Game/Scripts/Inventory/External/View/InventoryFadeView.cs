using DG.Tweening;
using Game.Scripts.Inventory.External.Controllers.Interfaces;
using Game.Scripts.Player.Runtime.Interfaces;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.Inventory.External.View
{
    /// <summary>
    /// Делает инвентарь прозрачным, когда игрок им не пользуется: через Idle Delay секунд панель плавно бледнеет до
    /// Idle Alpha. Добавили, применили или выбрали предмет (IInventoryUseEvents) либо навелись на интерактивный объект
    /// (IPlayerAimState) - панель снова видна как обычно, а отсчёт начинается заново. Пока прицел на объекте, отсчёт не
    /// идёт. Отсчёт - по времени игры: на паузе и в осмотре предмета (Time.timeScale = 0) он стоит.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(116)]
    public class InventoryFadeView : MonoBehaviour, ISequence, IUpdateSequence
    {
        [Inject] private IInventoryUseEvents m_InventoryUseEvents;
        [Inject] private IPlayerAimState m_AimState;

        [Tooltip("Панель инвентаря целиком (CanvasGroup на ней).")]
        [SerializeField] private CanvasGroup m_InventoryGroup;

        [Tooltip("Через сколько секунд без использования инвентарь становится прозрачным.")]
        [SerializeField, Min(0f)] private float m_IdleDelay = 5f;

        [Tooltip("Непрозрачность инвентаря, когда им не пользуются: 0 - не видно совсем, 1 - видно как обычно.")]
        [SerializeField, Range(0f, 1f)] private float m_IdleAlpha = 0.1f;

        [Tooltip("За сколько секунд инвентарь плавно становится прозрачным и за сколько появляется обратно.")]
        [SerializeField, Min(0f)] private float m_FadeDuration = 0.3f;

        private readonly CompositeDisposable m_Disposables = new();
        private Tween m_FadeTween;
        private float m_IdleTime;
        private bool m_IsTransparent;

        public void MethodInit()
        {
            m_InventoryGroup.alpha = 1f;

            m_InventoryUseEvents.InventoryUsed
                .Subscribe(_ => Show())
                .AddTo(m_Disposables);

            m_AimState.IsAimingAtInteractable
                .Subscribe(_ => Show())
                .AddTo(m_Disposables);
        }

        public void MethodStart()
        {
        }

        public void CustomUpdate()
        {
            if (m_IsTransparent || m_AimState.IsAimingAtInteractable.CurrentValue)
            {
                return;
            }

            m_IdleTime += Time.deltaTime;

            if (m_IdleTime >= m_IdleDelay)
            {
                m_IsTransparent = true;
                Fade(m_IdleAlpha);
            }
        }

        private void Show()
        {
            m_IdleTime = 0f;

            if (!m_IsTransparent)
            {
                return;
            }

            m_IsTransparent = false;
            Fade(1f);
        }

        // По реальному времени: если сразу после наведения начался осмотр предмета (игра на паузе), панель не застрянет
        // на полпути.
        private void Fade(float alpha)
        {
            m_FadeTween?.Kill();
            m_FadeTween = m_InventoryGroup
                .DOFade(alpha, m_FadeDuration)
                .SetUpdate(true);
        }

        private void OnDestroy()
        {
            m_FadeTween?.Kill();
            m_Disposables.Dispose();
        }
    }
}
