using DG.Tweening;
using Game.Scripts.LocationState.Runtime.Controllers;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.ShopMiniGame.View
{
    /// <summary>
    /// Ключ на столе продавщицы после выигрыша: «LeopardSeller кладет ключ на стол». Key - подбираемый ключ на столе,
    /// в сцене выключен. Выиграна в этой игре (после темноты) - ключ появляется через Show Delay секунд, или когда его
    /// положит продавщица (Show On Win выключен - она сама вызывает Show). Выиграна раньше (из сохранения) - ключ лежит
    /// сразу. Подобранный ключ после загрузки удаляет его PickupStateSaver - тогда его здесь нет.
    /// </summary>
    [JDIMonoController]
    public class ShopRewardKeyView : MonoBehaviour, ISequence, IShopRewardKey
    {
        [Tooltip("Подбираемый ключ на столе (InventoryPickup + PickupStateSaver). В сцене выключен.")]
        [SerializeField] private GameObject m_Key;

        [Tooltip("Ключ появляется сам после выигрыша. Выключить, когда его кладёт продавщица (она вызывает Show).")]
        [SerializeField] private bool m_ShowOnWin = true;

        [Tooltip("Через сколько секунд после выигрыша ключ появляется на столе (если Show On Win).")]
        [SerializeField, Min(0f)] private float m_ShowDelay;

        [Inject] private IShopMiniGame m_MiniGame;

        private readonly CompositeDisposable m_Disposables = new();
        private ShopMiniGamePhase m_LastPhase = ShopMiniGamePhase.Waiting;
        private Tween m_ShowTween;
        private bool m_IsShown;

        public bool IsShown => m_IsShown;

        public void MethodInit()
        {
        }

        public void MethodStart()
        {
            if (m_MiniGame == null)
            {
                Debug.LogError($"[ShopMiniGame] '{name}': нет мини-игры (IShopMiniGame) - ключ на столе не появится.", this);
                return;
            }

            m_MiniGame.Phase
                .Subscribe(OnPhaseChanged)
                .AddTo(m_Disposables);
        }

        public void Show()
        {
            m_ShowTween?.Kill();
            m_ShowTween = null;

            if (m_IsShown || m_MiniGame == null || m_MiniGame.Phase.CurrentValue != ShopMiniGamePhase.Won)
            {
                return;
            }

            m_IsShown = true;

            // Подобранный ключ PickupStateSaver выключил и удаляет - не включать его снова.
            if (m_Key == null || (m_Key.TryGetComponent(out PickupStateSaver saver) && saver.IsPickedUp))
            {
                return;
            }

            m_Key.SetActive(true);
        }

        private void OnPhaseChanged(ShopMiniGamePhase phase)
        {
            var previous = m_LastPhase;
            m_LastPhase = phase;

            if (phase != ShopMiniGamePhase.Won || previous == ShopMiniGamePhase.Won)
            {
                return;
            }

            // Выиграна раньше (сохранение) - ключ уже на столе.
            if (previous != ShopMiniGamePhase.Blackout)
            {
                Show();
                return;
            }

            if (!m_ShowOnWin)
            {
                return;
            }

            if (m_ShowDelay <= 0f)
            {
                Show();
                return;
            }

            m_ShowTween = DOVirtual.DelayedCall(m_ShowDelay, Show, false);
        }

        private void OnDestroy()
        {
            m_ShowTween?.Kill();
            m_Disposables.Dispose();
        }
    }
}
