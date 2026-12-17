using System.Collections.Generic;
using Game.Scripts.ShopMiniGame.Data;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.Scripts.ShopMiniGame.View
{
    /// <summary>
    /// Букеты на столе: каждый положенный букет появляется на своём месте из Delivery Points по порядку (первый - на
    /// первом дочернем объекте, второй - на втором...). Ставится модель из каталога (Model Prefab, без подбора), в мировых
    /// координатах места: места лежат внутри стола с большим масштабом, поэтому букет к ним не прикрепляется.
    /// </summary>
    [JDIMonoController]
    public class ShopDeliveredBouquetsView : MonoBehaviour, ISequence
    {
        [SerializeField] private BouquetCatalogSO m_Catalog;

        [Tooltip("Родитель мест на столе (DeliveryPoints): дети по порядку - места 1-го, 2-го, 3-го букета.")]
        [SerializeField] private Transform m_DeliveryPoints;

        [Inject] private IShopMiniGame m_MiniGame;

        private readonly CompositeDisposable m_Disposables = new();
        private readonly List<GameObject> m_Placed = new();

        // Что лежит на столе, по порядку.
        public IReadOnlyList<GameObject> Placed => m_Placed;

        public void MethodInit()
        {
        }

        public void MethodStart()
        {
            m_MiniGame.Delivered
                .Subscribe(Place)
                .AddTo(m_Disposables);
        }

        private void Place(ShopBouquetDelivery delivery)
        {
            if (m_Catalog == null || !m_Catalog.TryGetEntry(delivery.ObjectKey, out var entry) || entry.ModelPrefab == null)
            {
                Debug.LogWarning($"[ShopMiniGame] '{name}': нет модели букета '{delivery.ObjectKey}' в каталоге - на стол не поставлен.", this);
                return;
            }

            if (m_DeliveryPoints == null || delivery.Index >= m_DeliveryPoints.childCount)
            {
                Debug.LogWarning($"[ShopMiniGame] '{name}': нет места на столе для букета №{delivery.Index + 1}.", this);
                return;
            }

            var point = m_DeliveryPoints.GetChild(delivery.Index);
            var bouquet = Instantiate(entry.ModelPrefab, point.position, point.rotation);
            SceneManager.MoveGameObjectToScene(bouquet, gameObject.scene);
            m_Placed.Add(bouquet);
        }

        private void OnDestroy()
        {
            m_Disposables.Dispose();
        }
    }
}
