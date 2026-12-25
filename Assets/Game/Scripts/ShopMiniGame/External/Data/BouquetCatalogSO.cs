using System.Collections.Generic;
using Game.Scripts.Contracts;
using UnityEngine;

namespace Game.Scripts.ShopMiniGame.Data
{
    /// <summary>
    /// Каталог букетов мини-игры: какие предметы - букеты, какие из них правильные, какие ловушки, что ставить на
    /// полки и что класть на стол. Правильность букета берётся отсюда, а не из имени префаба.
    /// </summary>
    [CreateAssetMenu(menuName = "Game/Shop Mini Game/Bouquet Catalog", fileName = "BouquetCatalog")]
    public class BouquetCatalogSO : ItemCategorySO
    {
        [SerializeField] private List<BouquetCatalogEntry> m_Entries = new();

        public IReadOnlyList<BouquetCatalogEntry> Entries => m_Entries;

        public override bool Contains(string objectKey)
        {
            return TryGetEntry(objectKey, out _);
        }

        public bool IsCorrect(string objectKey)
        {
            return TryGetEntry(objectKey, out var entry) && entry.Kind == BouquetKind.Correct;
        }

        public bool TryGetEntry(string objectKey, out BouquetCatalogEntry entry)
        {
            if (!string.IsNullOrEmpty(objectKey))
            {
                foreach (var candidate in m_Entries)
                {
                    if (candidate != null && candidate.ObjectKey == objectKey)
                    {
                        entry = candidate;
                        return true;
                    }
                }
            }

            entry = null;
            return false;
        }

        public void GetEntries(BouquetKind kind, List<BouquetCatalogEntry> result)
        {
            result.Clear();

            foreach (var entry in m_Entries)
            {
                if (entry != null && entry.Kind == kind)
                {
                    result.Add(entry);
                }
            }
        }
    }
}
