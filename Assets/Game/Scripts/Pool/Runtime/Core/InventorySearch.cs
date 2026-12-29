using System.Collections.Generic;
using Game.Scripts.Inventory;
using Game.Scripts.Inventory.External.Controllers.Interfaces;

namespace Game.Scripts.Pool.Runtime.Core
{
    /// <summary>
    /// Предмет в инвентаре по его ключу (ObjectKey): есть ли он и как его забрать. Держать предмет в руках не нужно.
    /// </summary>
    public static class InventorySearch
    {
        private static readonly List<KeyValuePair<IInventoryObject, int>> s_Items = new();

        /// <summary>Предмет есть в инвентаре.</summary>
        public static bool Has(IInventoryContent content, string itemKey)
        {
            return FindCell(content, itemKey) >= 0;
        }

        /// <summary>Взять предмет в руки. false - его нет.</summary>
        public static bool TrySelect(IInventoryContent content, IInventoryGetObject hands, string itemKey)
        {
            int cell = hands != null ? FindCell(content, itemKey) : -1;

            if (cell < 0)
            {
                return false;
            }

            hands.SelectedInventoryObject(cell);
            return true;
        }

        private static int FindCell(IInventoryContent content, string itemKey)
        {
            if (content == null || string.IsNullOrEmpty(itemKey))
            {
                return -1;
            }

            content.GetItems(s_Items);
            int cell = s_Items.FindIndex(item => item.Key != null && item.Key.ObjectKey == itemKey);
            s_Items.Clear();
            return cell;
        }
    }
}
