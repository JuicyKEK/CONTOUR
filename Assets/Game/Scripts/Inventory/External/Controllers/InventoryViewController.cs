using System.Collections.Generic;
using Game.Scripts.Inventory.External.Controllers.Interfaces;
using Game.Scripts.Inventory.External.Data;
using Game.Scripts.Inventory.Runtime.View;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.Inventory.Controllers
{
    /// <summary>
    /// Панель инвентаря: показывает ячейки и выделяет выбранную по состоянию инвентаря (<see cref="IInventoryState"/>).
    /// Подписывается до загрузки сохранения (InventorySaveController).
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(101)]
    public class InventoryViewController : MonoBehaviour, ISequence
    {
        [SerializeField] private InventoryItemView m_InventoryItemViewPrefab;
        [SerializeField] private Transform m_InventoryItemTransform;

        [Inject] private IInventoryState m_InventoryState;
        [Inject] private IInventoryIconLoader m_IconLoader;

        private readonly CompositeDisposable m_Disposables = new();
        private List<InventoryItemView> m_InventoryItemViews = new List<InventoryItemView>();

        public void MethodInit()
        {
            m_InventoryState.Cells
                .Subscribe(UpdateInventoryView)
                .AddTo(m_Disposables);

            m_InventoryState.SelectedIndex
                .Subscribe(UpdateInventorySelectedView)
                .AddTo(m_Disposables);
        }

        public void MethodStart()
        {
        }

        private void UpdateInventoryView(IReadOnlyList<InventoryCellData> cells)
        {
            DisableAllInventoryView();

            for (int i = 0; i < cells.Count; i++)
            {
                GetItemView(i).Init(cells[i].IconAddress, cells[i].Count, m_IconLoader);
            }
        }

        private void UpdateInventorySelectedView(int selectedIndex)
        {
            DisableSelectedAllInventoryView();

            // Инвентарь пуст - выделять нечего.
            if (selectedIndex >= m_InventoryState.Cells.CurrentValue.Count)
            {
                return;
            }

            GetItemView(selectedIndex).SetSelected(true);
        }

        private void DisableAllInventoryView()
        {
            for (int i = 0; i < m_InventoryItemViews.Count; i++)
            {
                m_InventoryItemViews[i].gameObject.SetActive(false);
            }
        }
        
        private void DisableSelectedAllInventoryView()
        {
            for (int i = 0; i < m_InventoryItemViews.Count; i++)
            {
                m_InventoryItemViews[i].SetSelected(false);
            }
        }

        private InventoryItemView GetItemView(int index)
        {
            if (index + 1 > m_InventoryItemViews.Count)
            {
                m_InventoryItemViews.Add(Instantiate(m_InventoryItemViewPrefab, m_InventoryItemTransform));
            }
            
            return m_InventoryItemViews[index];
        }

        private void OnDestroy()
        {
            m_Disposables.Dispose();
        }
    }
}