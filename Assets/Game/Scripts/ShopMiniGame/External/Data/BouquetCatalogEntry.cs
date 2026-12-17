using System;
using UnityEngine;

namespace Game.Scripts.ShopMiniGame.Data
{
    /// <summary>
    /// Букет в каталоге мини-игры: ключ предмета в инвентаре, вид, что ставится на полку и что кладётся на стол.
    /// </summary>
    [Serializable]
    public class BouquetCatalogEntry
    {
        [Tooltip("Ключ предмета (ObjectKey) в инвентаре - как у InventoryPickup на префабе подбора.")]
        [SerializeField] private string m_ObjectKey;

        [SerializeField] private BouquetKind m_Kind;

        [Tooltip("Что ставится на полку (префаб подбора). Пусто - Model Prefab.")]
        [SerializeField] private GameObject m_PickupPrefab;

        [Tooltip("Модель букета без подбора: её кладут на стол.")]
        [SerializeField] private GameObject m_ModelPrefab;

        public string ObjectKey => m_ObjectKey;
        public BouquetKind Kind => m_Kind;
        public GameObject ModelPrefab => m_ModelPrefab;
        public GameObject SpawnPrefab => m_PickupPrefab != null ? m_PickupPrefab : m_ModelPrefab;
    }
}
