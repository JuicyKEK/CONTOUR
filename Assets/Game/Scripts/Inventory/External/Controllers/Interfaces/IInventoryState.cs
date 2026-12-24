using System.Collections.Generic;
using Game.Scripts.Inventory.External.Data;
using R3;

namespace Game.Scripts.Inventory.External.Controllers.Interfaces
{
    /// <summary>
    /// Состояние инвентаря для видов - только чтение. Даёт InventoryController; на него подписан InventoryViewController.
    /// </summary>
    public interface IInventoryState
    {
        /// <summary>
        /// Ячейки по порядку. Новое значение - после каждого изменения содержимого.
        /// </summary>
        ReadOnlyReactiveProperty<IReadOnlyList<InventoryCellData>> Cells { get; }

        /// <summary>
        /// Номер выбранной ячейки. Приходит при каждом выборе, даже если выбрали ту же ячейку.
        /// </summary>
        ReadOnlyReactiveProperty<int> SelectedIndex { get; }
    }
}
