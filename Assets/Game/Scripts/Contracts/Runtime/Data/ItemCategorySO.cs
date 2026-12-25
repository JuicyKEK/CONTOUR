using UnityEngine;

namespace Game.Scripts.Contracts
{
    /// <summary>
    /// Набор предметов (<see cref="IItemCategory"/>), который задаётся ассетом: поле этого типа в инспекторе принимает
    /// любой такой набор, например каталог букетов мини-игры (BouquetCatalogSO).
    /// </summary>
    public abstract class ItemCategorySO : ScriptableObject, IItemCategory
    {
        public abstract bool Contains(string objectKey);
    }
}
