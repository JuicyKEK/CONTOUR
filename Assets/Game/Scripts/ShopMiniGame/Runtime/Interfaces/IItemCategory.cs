namespace Game.Scripts.ShopMiniGame
{
    /// <summary>
    /// Набор предметов одного рода по ключу предмета (ObjectKey): например, все букеты мини-игры (BouquetCatalogSO).
    /// </summary>
    public interface IItemCategory
    {
        bool Contains(string objectKey);
    }
}
