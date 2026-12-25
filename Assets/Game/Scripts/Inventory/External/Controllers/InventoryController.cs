using System;
using System.Collections.Generic;
using Game.Scripts.Contracts;
using Game.Scripts.Inventory.Controllers.Interfaces;
using Game.Scripts.Inventory.External.Controllers.Interfaces;
using Game.Scripts.Inventory.External.Data;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.Inventory.Controllers
{
    /// <summary>
    /// Инвентарь игрока: предметы по ячейкам и выбранная ячейка (предмет в руках). Первый предмет выбирается сам, дальше
    /// выбирают цифрами и колёсиком. Состояние отдаёт видам (<see cref="IInventoryState"/>), об использовании сообщает
    /// через <see cref="IInventoryUseEvents"/>.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(100)]
    public class InventoryController : MonoBehaviour, IInventoryAdd, IInventoryGetObject, IInventoryContent, IInventoryState,
        IInventoryUseEvents, ISequence
    {
        [Inject] private IInputSelectionActions m_inputSelectionActions;

        private readonly ReactiveProperty<IReadOnlyList<InventoryCellData>> m_Cells = new(Array.Empty<InventoryCellData>());
        // Без сравнения: повторный выбор той же ячейки - тоже выбор.
        private readonly ReactiveProperty<int> m_SelectedIndex = new(0, null);
        private readonly Subject<Unit> m_InventoryUsed = new();
        private IInventoryDataController m_InventoryDataController = new InventoryDataController();

        public ReadOnlyReactiveProperty<IReadOnlyList<InventoryCellData>> Cells => m_Cells;
        public ReadOnlyReactiveProperty<int> SelectedIndex => m_SelectedIndex;
        public Observable<Unit> InventoryUsed => m_InventoryUsed;

        public void MethodInit()
        {
            
        }

        public void MethodStart()
        {
            m_inputSelectionActions.AddPressKeyboardNumbersAction(SelectedInventoryObject);
            m_inputSelectionActions.AddScrollMouseAction(TryScrollInventoryObjects);
        }
        
        public void AddItem(IInventoryObject item)
        {
            m_InventoryDataController.AddItemToInventory(item);
            PublishCells();

            if (m_InventoryDataController.GetInventoryDataObjects().InventoryObjects.Count == 1)
            {
                SelectedInventoryObject(0);
            }
        }

        public void SelectedInventoryObject(int selectedIndex)
        {    
            var inventoryObjects = m_InventoryDataController.GetInventoryDataObjects().InventoryObjects;

            // Список ячеек создаётся при первом добавлении предмета - до этого цифрам выбирать нечего.
            if (inventoryObjects == null || selectedIndex < 0 || selectedIndex >= inventoryObjects.Count)
            {
                return;
            }

            m_SelectedIndex.Value = selectedIndex;
            m_InventoryUsed.OnNext(Unit.Default);
        }

        public IInventoryObject GetInventoryObject(int itemId)
        {
            return m_InventoryDataController.PeekInventoryObject(itemId);
        }

        public IInventoryObject GetInventorySelectedObject()
        {
            if (m_InventoryDataController.GetInventoryDataObjects().InventoryObjects == null ||
                m_InventoryDataController.GetInventoryDataObjects().InventoryObjects.Count == 0)
            {
                return null;
            }
            
            return GetInventoryObject(m_SelectedIndex.Value);
        }

        public void DeleteSelectedInventoryObject()
        {
            m_InventoryDataController.DeleteInventoryObject(m_SelectedIndex.Value);
            PublishCells();

            int count = m_InventoryDataController.GetInventoryDataObjects().InventoryObjects.Count;

            if (count == 0)
            {
                m_SelectedIndex.Value = 0;
                return;
            }

            // Ячейка выбранного предмета осталась - выбор на ней; закончилась и была последней - выбор на новой последней.
            SelectedInventoryObject(Mathf.Min(m_SelectedIndex.Value, count - 1));
        }

        public void GetItems(List<KeyValuePair<IInventoryObject, int>> result)
        {
            result.Clear();

            var inventoryObjects = m_InventoryDataController.GetInventoryDataObjects().InventoryObjects;

            if (inventoryObjects == null)
            {
                return;
            }

            for (int i = 0; i < inventoryObjects.Count; i++)
            {
                result.Add(new KeyValuePair<IInventoryObject, int>(inventoryObjects[i].Peek(), inventoryObjects[i].Count));
            }
        }

        public void ClearItems()
        {
            var inventoryData = m_InventoryDataController.GetInventoryDataObjects();

            // Список ячеек создаётся при первом добавлении предмета - пустой инвентарь чистить не нужно.
            if (inventoryData.InventoryObjects == null)
            {
                return;
            }

            inventoryData.InventoryObjects.Clear();
            PublishCells();
            m_SelectedIndex.Value = 0;
        }

        private void PublishCells()
        {
            var inventoryObjects = m_InventoryDataController.GetInventoryDataObjects().InventoryObjects;
            var cells = new InventoryCellData[inventoryObjects.Count];

            for (int i = 0; i < cells.Length; i++)
            {
                cells[i] = new InventoryCellData(inventoryObjects[i].Peek().IconAddress, inventoryObjects[i].Count);
            }

            m_Cells.Value = cells;
            m_InventoryUsed.OnNext(Unit.Default);
        }

        private void TryScrollInventoryObjects(float scroll)
        {
            if (m_InventoryDataController.GetInventoryDataObjects() == null ||
                m_InventoryDataController.GetInventoryDataObjects().InventoryObjects == null)
            {
                return;
            }
            
            if (scroll != 0 && m_InventoryDataController.GetInventoryDataObjects().InventoryObjects.Count > 0)
            {
                ChangeCurrentSelectObject(scroll < 0 ? 1 : -1);
            }
        }

        private void ChangeCurrentSelectObject(int step)
        {
            int count = m_InventoryDataController.GetInventoryDataObjects().InventoryObjects.Count;
            int selectedIndex = m_SelectedIndex.Value + step;

            if (selectedIndex < 0)
            {
                selectedIndex = count - 1;
            }

            if (selectedIndex >= count)
            {
                selectedIndex = 0;
            }

            SelectedInventoryObject(selectedIndex);
        }

        private void OnDestroy()
        {
            m_Cells.Dispose();
            m_SelectedIndex.Dispose();
            m_InventoryUsed.Dispose();
        }
    }
}