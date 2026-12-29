using System.Collections.Generic;
using Game.Scripts.Audio.Interfaces;
using Game.Scripts.Contracts;
using Game.Scripts.InteractionHints;
using Game.Scripts.Inventory;
using Game.Scripts.Inventory.Controllers.Interfaces;
using Game.Scripts.Inventory.External.Controllers.Interfaces;
using Game.Scripts.Inventory.External.Data;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.Basement.Controllers
{
    /// <summary>
    /// Куча угля: по E игрок берёт кусок в инвентарь, и он сразу выбран (в руках). Куча не кончается, но с собой можно нести
    /// только один кусок. Звук - SoundPlayer на этом же объекте, подсказка «уголь уже есть» - InteractionHint.
    /// </summary>
    [JDIMonoController]
    public class CoalPile : MonoBehaviour, IInteraction, IInteractionHintCondition, ISoundPlay
    {
        [Tooltip("Ключ предмета: такой же у топки двигателя (InteractWithKey).")]
        [SerializeField] private string m_ItemKey = "Coal";
        [Tooltip("Ключ (адрес) иконки предмета в Addressables - группа InventoryIcons.")]
        [SerializeField] private string m_IconAddress = "Coal";

        [Inject(IsOptional = true)] private IInventoryAdd m_Inventory;
        [Inject(IsOptional = true)] private IInventoryContent m_Content;
        [Inject(IsOptional = true)] private IInventoryGetObject m_Selection;

        private readonly List<KeyValuePair<IInventoryObject, int>> m_Items = new();
        private readonly Subject<Unit> m_IsPlaySound = new();
        private bool m_WasRefused;

        public Subject<Unit> IsPlaySound => m_IsPlaySound;

        public void Interact()
        {
            if (m_Inventory == null || m_Content == null)
            {
                return;
            }

            m_WasRefused = FindCoal() >= 0;

            if (!m_WasRefused)
            {
                m_Inventory.AddItem(new InventoryItemData(m_ItemKey, m_IconAddress));
                m_IsPlaySound.OnNext(Unit.Default);
            }

            int cell = FindCoal();

            if (cell >= 0)
            {
                m_Selection?.SelectedInventoryObject(cell);
            }
        }

        public bool CanShowHint()
        {
            return m_WasRefused;
        }

        private int FindCoal()
        {
            m_Content.GetItems(m_Items);
            return m_Items.FindIndex(item => item.Key != null && item.Key.ObjectKey == m_ItemKey);
        }

        private void OnDestroy()
        {
            m_IsPlaySound.Dispose();
        }
    }
}
