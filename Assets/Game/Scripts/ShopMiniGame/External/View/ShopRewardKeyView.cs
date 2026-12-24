using Game.Scripts.LocationState.Runtime.Controllers;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.ShopMiniGame.View
{
    /// <summary>
    /// Ключ на столе продавщицы после выигрыша: «LeopardSeller кладет ключ на стол». Key - подбираемый ключ на столе,
    /// в сцене выключен; включается, когда ключ положен (<see cref="IShopRewardKey.IsShown"/>) - когда это, решает мини-игра.
    /// Подобранный ключ после загрузки удаляет его PickupStateSaver - тогда его здесь нет.
    /// </summary>
    [JDIMonoController]
    public class ShopRewardKeyView : MonoBehaviour, ISequence
    {
        [Tooltip("Подбираемый ключ на столе (InventoryPickup + PickupStateSaver). В сцене выключен.")]
        [SerializeField] private GameObject m_Key;

        [Inject] private IShopRewardKey m_RewardKey;

        private readonly CompositeDisposable m_Disposables = new();

        public void MethodInit()
        {
        }

        public void MethodStart()
        {
            if (m_RewardKey == null)
            {
                Debug.LogError($"[ShopMiniGame] '{name}': нет мини-игры (IShopRewardKey) - ключ на столе не появится.", this);
                return;
            }

            m_RewardKey.IsShown
                .Where(isShown => isShown)
                .Subscribe(_ => ShowKey())
                .AddTo(m_Disposables);
        }

        private void ShowKey()
        {
            // Подобранный ключ PickupStateSaver выключил и удаляет - не включать его снова.
            if (m_Key == null || (m_Key.TryGetComponent(out PickupStateSaver saver) && saver.IsPickedUp))
            {
                return;
            }

            m_Key.SetActive(true);
        }

        private void OnDestroy()
        {
            m_Disposables.Dispose();
        }
    }
}
