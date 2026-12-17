using Game.Scripts.InteractionObjects.Controllers;
using Game.Scripts.Inventory.External.Controllers.Interfaces;
using JuicyDI;
using JuicyDI.Attributes;
using R3;

namespace Game.Scripts.ShopMiniGame.Controllers
{
    /// <summary>
    /// Стол продавщицы, на который кладут букеты (коллайдер DeliveryZone). Наследник InteractWithKey: вместо одного ключа
    /// предмета - любой букет мини-игры (IShopMiniGame.Bouquets). Игрок нажал E, когда в руках букет и идёт время, - букет
    /// кладётся на стол (IShopMiniGameCommands.TryDeliver; на место на столе его ставит ShopDeliveredBouquetsView) и уходит
    /// из инвентаря. Что было в руках, стол запоминает для подсказки (NotBouquetInHandsHintCondition).
    /// Key Item Key и Consume Item базового класса оставить пустыми: букет из рук забирает сам стол.
    /// </summary>
    [JDIMonoController]
    public class BouquetDeliveryPoint : InteractWithKey, IBouquetDeliveryPoint, ISequence
    {
        [Inject] private IShopMiniGame m_MiniGame;
        [Inject] private IShopMiniGameCommands m_Commands;
        [Inject] private IInventoryGetObject m_Hands;

        private readonly CompositeDisposable m_Disposables = new();
        private string m_ItemKey;

        public bool IsLastItemBouquet { get; private set; }

        public void MethodInit()
        {
        }

        public void MethodStart()
        {
            InteractAction
                .Subscribe(_ => Deliver())
                .AddTo(m_Disposables);
        }

        protected override bool IsKeyInHands()
        {
            var item = m_Hands?.GetInventorySelectedObject();
            m_ItemKey = item?.ObjectKey;
            IsLastItemBouquet = m_ItemKey != null && m_MiniGame?.Bouquets != null && m_MiniGame.Bouquets.Contains(m_ItemKey);
            return IsLastItemBouquet && m_Commands.CanDeliver(m_ItemKey);
        }

        private void Deliver()
        {
            if (m_Commands.TryDeliver(m_ItemKey))
            {
                m_Hands.DeleteSelectedInventoryObject();
            }
        }

        private void OnDestroy()
        {
            m_Disposables.Dispose();
        }
    }
}
