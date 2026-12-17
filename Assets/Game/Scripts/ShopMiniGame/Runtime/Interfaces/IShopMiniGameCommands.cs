namespace Game.Scripts.ShopMiniGame
{
    /// <summary>
    /// Команды мини-игры в магазине: старт (ShopStartTrigger) и букет на стол (BouquetDeliveryPoint). Даёт
    /// ShopMiniGameController.
    /// </summary>
    public interface IShopMiniGameCommands
    {
        // Старт: дверь за игроком, сохранение, время пошло, сигнал сюжету. false - игра уже начиналась.
        bool StartGame();

        // Можно ли сейчас положить этот предмет на стол: идёт время и предмет - букет мини-игры.
        bool CanDeliver(string objectKey);

        // Положить букет на стол. false - нельзя (см. CanDeliver).
        bool TryDeliver(string objectKey);
    }
}
