using System.Collections.Generic;
using Game.Scripts.InteractionHints;
using Game.Scripts.InteractionObjects.Controllers;
using Game.Scripts.Inventory;
using Game.Scripts.Inventory.External.Controllers.Interfaces;
using GBS;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.Workshop.Controllers
{
    /// <summary>
    /// Считыватель пропуска. Наследник InteractWithKey: пропуск не обязательно держать в руках - нажали E, пропуск есть в
    /// инвентаре, он принят и остаётся у игрока. Сюжету об этом сообщает StorySignalInteractWithKey на этом же объекте, дверь
    /// открывает граф. Пропуска нет - отказ (<see cref="Refused"/>) и подсказка (InteractionHint на этом же объекте).
    /// Key Item Key и Consume Item базового класса оставить пустыми.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(130)]
    public class PassReader : InteractWithKey, IInteractionHintCondition, ISequence
    {
        [Header("Пропуск")]
        [Tooltip("Ключ (ObjectKey) пропуска в инвентаре.")]
        [SerializeField] private string m_PassItemKey = "Scientist Pass";
        [Tooltip("Флаг сюжета: пропуск уже принят, считыватель больше не нужен.")]
        [SerializeField, StoryKey(StoryKeyKind.Flag)] private string m_AcceptedFlag;
        [Tooltip("На что смотрит игрок: пропуск принят - выключается.")]
        [SerializeField] private Collider m_Area;

        [Inject(IsOptional = true)] private IInventoryContent m_Content;
        [Inject(IsOptional = true)] private IStoryState m_State;

        private readonly Subject<Unit> m_Refused = new();
        private readonly List<KeyValuePair<IInventoryObject, int>> m_Items = new();
        private bool m_WasRefused;

        /// <summary>Нажали, а пропуска нет.</summary>
        public Observable<Unit> Refused => m_Refused;

        public void MethodInit()
        {
        }

        public void MethodStart()
        {
            if (m_State == null)
            {
                return;
            }

            m_State.Changed += OnStoryChanged;
            UpdateArea();
        }

        public bool CanShowHint()
        {
            return m_WasRefused;
        }

        protected override bool IsKeyInHands()
        {
            m_Items.Clear();
            m_Content?.GetItems(m_Items);
            m_WasRefused = m_Items.FindIndex(item => item.Key != null && item.Key.ObjectKey == m_PassItemKey) < 0;

            if (m_WasRefused)
            {
                m_Refused.OnNext(Unit.Default);
            }

            return !m_WasRefused;
        }

        private void OnStoryChanged(string key)
        {
            if (key == m_AcceptedFlag)
            {
                UpdateArea();
            }
        }

        private void UpdateArea()
        {
            m_Area.enabled = !m_State.GetFlag(m_AcceptedFlag);
        }

        private void OnDestroy()
        {
            if (m_State != null)
            {
                m_State.Changed -= OnStoryChanged;
            }

            m_Refused.Dispose();
        }
    }
}
