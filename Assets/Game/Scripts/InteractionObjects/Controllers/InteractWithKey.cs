using Game.Scripts.InteractionObjects.Interfaces;
using Game.Scripts.Inventory;
using Game.Scripts.Inventory.External.Controllers.Interfaces;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.InteractionObjects.Controllers
{
    /// <summary>
    /// Базовый класс для интеракции с объектом, как с ключом так и без
    /// </summary>
    [JDIMonoController]
    public class InteractWithKey : MonoBehaviour, IInteraction, IInteractWithKey
    {
        public Subject<Unit> InteractAction => _interactAction;
        
        [Header("Ключ")]
        [Tooltip("Ключ (ObjectKey) предмета инвентаря для взаимодействия")]
        [SerializeField] private string m_KeyItemKey;
        [Tooltip("Предмет забирается из инвентаря после взаимодействия")]
        [SerializeField] private bool m_ConsumeItem;

        [Inject] private IInventoryGetObject m_Inventory;
        
        private Subject<Unit> _interactAction = new Subject<Unit>();

        public void Interact()
        {
            if (IsKeyInHands())
            {
                if (m_ConsumeItem && !string.IsNullOrEmpty(m_KeyItemKey))
                {
                    m_Inventory.DeleteSelectedInventoryObject();
                }

                _interactAction.OnNext(Unit.Default);
            }
        }
        
        protected virtual bool IsKeyInHands()
        {
            if (string.IsNullOrEmpty(m_KeyItemKey))
            {
                return true;
            }
            
            if (m_Inventory == null)
            {
                return false;
            }

            var selectedObject = m_Inventory.GetInventorySelectedObject();
            return selectedObject != null && selectedObject.ObjectKey == m_KeyItemKey;
        }
    }
}