namespace Game.Scripts.Inventory.External.Data
{
    /// <summary>
    /// Ячейка инвентаря для вида: ключ иконки в Addressables и сколько таких предметов.
    /// </summary>
    public readonly struct InventoryCellData
    {
        public readonly string IconAddress;
        public readonly int Count;

        public InventoryCellData(string iconAddress, int count)
        {
            IconAddress = iconAddress;
            Count = count;
        }
    }
}
