namespace Game.Scripts.ShopMiniGame
{
    /// <summary>
    /// Стол, на который кладут букеты (BouquetDeliveryPoint): что было в руках при последнем нажатии E на нём.
    /// </summary>
    public interface IBouquetDeliveryPoint
    {
        // false - в руках был не букет или ничего.
        bool IsLastItemBouquet { get; }
    }
}
