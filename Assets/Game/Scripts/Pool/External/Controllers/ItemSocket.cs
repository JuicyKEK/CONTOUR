using Game.Scripts.InteractionHints;
using Game.Scripts.InteractionObjects.Controllers;
using Game.Scripts.Inventory.External.Controllers.Interfaces;
using Game.Scripts.Pool.Runtime.Core;
using GBS;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.Pool.Controllers
{
    /// <summary>
    /// Пустое гнездо, в которое ставят предмет из инвентаря (предохранитель в щит). Наследник InteractWithKey: предмет не
    /// обязательно держать в руках. Нажали E, предмет есть - он уходит из инвентаря и встаёт в гнездо, предмета нет -
    /// подсказка (InteractionHint на этом же объекте). Что гнездо занято, помнит флаг сюжета.
    /// Key Item Key и Consume Item базового класса оставить пустыми: предмет забирает само гнездо.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(130)]
    public class ItemSocket : InteractWithKey, IInteractionHintCondition, ISequence
    {
        [Header("Гнездо")]
        [Tooltip("Ключ (ObjectKey) предмета, который сюда ставят.")]
        [SerializeField] private string m_ItemKey = "Fuse";
        [Tooltip("Флаг сюжета: предмет на месте. Ставит само гнездо.")]
        [SerializeField, StoryKey(StoryKeyKind.Flag)] private string m_FilledFlag;
        [Tooltip("Коллайдер, на который смотрит игрок: гнездо занято - выключается.")]
        [SerializeField] private Collider m_Area;

        // В сцене без ядра игры нет ни инвентаря, ни сюжета.
        [Inject(IsOptional = true)] private IInventoryContent m_Content;
        [Inject(IsOptional = true)] private IInventoryGetObject m_Hands;
        [Inject(IsOptional = true)] private IStoryState m_State;

        private readonly ReactiveProperty<bool> m_IsFilled = new(false);
        private readonly CompositeDisposable m_Disposables = new();

        /// <summary>Предмет на месте.</summary>
        public ReadOnlyReactiveProperty<bool> IsFilled => m_IsFilled;

        public void MethodInit()
        {
        }

        public void MethodStart()
        {
            m_IsFilled.Value = m_State != null && m_State.GetFlag(m_FilledFlag);
            m_IsFilled.Subscribe(isFilled => m_Area.enabled = !isFilled).AddTo(m_Disposables);
            InteractAction.Subscribe(_ => Fill()).AddTo(m_Disposables);
        }

        public bool CanShowHint()
        {
            return !m_IsFilled.Value;
        }

        protected override bool IsKeyInHands()
        {
            return !m_IsFilled.Value && InventorySearch.TrySelect(m_Content, m_Hands, m_ItemKey);
        }

        private void Fill()
        {
            m_Hands.DeleteSelectedInventoryObject();
            m_IsFilled.Value = true;
            m_State?.SetFlag(m_FilledFlag, true);
        }

        private void OnDestroy()
        {
            m_Disposables.Dispose();
            m_IsFilled.Dispose();
        }
    }
}
