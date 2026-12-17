namespace Game.Scripts.ShopMiniGame
{
    /// <summary>
    /// Букет положен на стол: его место по порядку (0 - первое) и ключ предмета.
    /// </summary>
    public readonly struct ShopBouquetDelivery
    {
        public readonly int Index;
        public readonly string ObjectKey;

        public ShopBouquetDelivery(int index, string objectKey)
        {
            Index = index;
            ObjectKey = objectKey;
        }
    }
}
