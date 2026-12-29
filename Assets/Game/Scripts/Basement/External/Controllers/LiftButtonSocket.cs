using System.Collections.Generic;
using Game.Scripts.InteractionHints;
using Game.Scripts.InteractionObjects.Controllers;
using Game.Scripts.Inventory;
using Game.Scripts.Inventory.External.Controllers.Interfaces;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.Basement.Controllers
{
    /// <summary>
    /// Панель лифта, в которой не хватает кнопки. Наследник InteractWithKey: предмет не обязательно держать в руках. Игрок
    /// нажал E на панели, кнопка есть в инвентаре - она уходит оттуда и встаёт в гнездо; кнопки нет - подсказка
    /// (InteractionHint на этом же объекте). Кнопка на месте - панель больше не нажимается, нажимается сама кнопка
    /// (LiftButton). Поставленную кнопку помнит LiftButtonStateSaver.
    /// Key Item Key и Consume Item базового класса оставить пустыми: кнопку из инвентаря забирает само гнездо.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(130)]
    public class LiftButtonSocket : InteractWithKey, IInteractionHintCondition, ISequence
    {
        [Header("Кнопка лифта")]
        [Tooltip("Ключ (ObjectKey) кнопки в инвентаре.")]
        [SerializeField] private string m_ButtonItemKey = "Lift Button";
        [Tooltip("Кнопка на месте с самого начала - ставить ничего не нужно.")]
        [SerializeField] private bool m_IsInstalledInScene;

        [Tooltip("Вся панель: нажимается, пока кнопки нет.")]
        [SerializeField] private Collider m_PanelCollider;
        [Tooltip("Сама кнопка: нажимается, когда она на месте.")]
        [SerializeField] private Collider m_ButtonCollider;

        [Inject(IsOptional = true)] private IInventoryContent m_Content;
        [Inject(IsOptional = true)] private IInventoryGetObject m_Hands;

        private readonly ReactiveProperty<bool> m_IsInstalled = new(false);
        private readonly CompositeDisposable m_Disposables = new();
        private readonly List<KeyValuePair<IInventoryObject, int>> m_Items = new();

        /// <summary>Кнопка на месте.</summary>
        public ReadOnlyReactiveProperty<bool> IsInstalled => m_IsInstalled;

        public bool IsInstalledInScene => m_IsInstalledInScene;

        public void MethodInit()
        {
            if (m_IsInstalledInScene)
            {
                m_IsInstalled.Value = true;
            }
        }

        public void MethodStart()
        {
            InteractAction.Subscribe(_ => Install()).AddTo(m_Disposables);
            m_IsInstalled.Subscribe(UpdateColliders).AddTo(m_Disposables);
        }

        /// <summary>Кнопка уже стояла, когда игру сохранили.</summary>
        public void RestoreInstalled()
        {
            m_IsInstalled.Value = true;
        }

        public bool CanShowHint()
        {
            return !m_IsInstalled.Value;
        }

        /// <summary>Кнопка есть в инвентаре - берём её в руки.</summary>
        protected override bool IsKeyInHands()
        {
            if (m_Content == null || m_Hands == null)
            {
                return false;
            }

            m_Content.GetItems(m_Items);
            int cell = m_Items.FindIndex(item => item.Key != null && item.Key.ObjectKey == m_ButtonItemKey);

            if (cell < 0)
            {
                return false;
            }

            m_Hands.SelectedInventoryObject(cell);
            return true;
        }

        private void Install()
        {
            m_Hands.DeleteSelectedInventoryObject();
            m_IsInstalled.Value = true;
        }

        private void UpdateColliders(bool isInstalled)
        {
            m_PanelCollider.enabled = !isInstalled;
            m_ButtonCollider.enabled = isInstalled;
        }

        private void OnDestroy()
        {
            m_Disposables.Dispose();
            m_IsInstalled.Dispose();
        }
    }
}
