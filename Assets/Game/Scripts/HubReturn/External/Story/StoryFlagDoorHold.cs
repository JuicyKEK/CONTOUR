using Game.Scripts.InteractionObjects.Interfaces;
using GBS;
using JuicyDI;
using JuicyDI.Attributes;
using UnityEngine;

namespace Game.Scripts.HubReturn.Story
{
    /// <summary>
    /// Пока поднят флаг сюжета, дверь держится запертой в заданном положении (открытой или закрытой); флаг сняли - замок
    /// снимается, дверь остаётся, как стоит, и дальше работает как обычно. Подходит и для двери без взаимодействия (решётка 01_3
    /// у хаба, NonInteractionDoor: её открывает кнопка), и для InteractionDoor - любая IRestorableDoor.
    /// Нужна мимику у решётки: «открыл сразу» - решётка открыта и заперта, пока мимик не исчез; «проверил документы» - закрыта и
    /// заперта с сигнала документов до его исчезновения. StoryFlagDoorState для этого не подходит: она только для InteractionDoor
    /// и ничего не делает, когда флаг снимают.
    /// Положение ставится сразу, без анимации и звука (RestoreState); в обычном ходе этапа дверь уже стоит так, как нужно.
    /// </summary>
    // После HubReturnStoryEffects (120): хаб загрузили заново, мимика больше нет - эффекты уже сняли флаги удержания его графа.
    [JDIMonoController]
    [SequenceParticipant(130)]
    public class StoryFlagDoorHold : MonoBehaviour, ISequence
    {
        [Tooltip("Дверь: NonInteractionDoor, InteractionDoor или другая IRestorableDoor.")]
        [SerializeField] private MonoBehaviour m_Door;

        [Tooltip("Флаг сюжета: пока он поднят, дверь заперта в положении ниже.")]
        [SerializeField, StoryKey(StoryKeyKind.Flag)] private string m_FlagKey;

        [Tooltip("Держать дверь открытой (иначе закрытой).")]
        [SerializeField] private bool m_Open;

        // В сцене без ядра игры сюжета нет.
        [Inject(IsOptional = true)] private IStoryState m_State;

        private IRestorableDoor m_RestorableDoor;
        private bool m_IsHolding;

        public void MethodInit()
        {
        }

        public void MethodStart()
        {
            m_RestorableDoor = m_Door as IRestorableDoor;

            if (m_RestorableDoor == null || m_State == null || string.IsNullOrEmpty(m_FlagKey))
            {
                if (m_State != null)
                {
                    Debug.LogWarning($"[{nameof(StoryFlagDoorHold)}] {name}: не назначена дверь (IRestorableDoor) или ключ флага.", this);
                }

                return;
            }

            m_State.Changed += OnStoryChanged;
            Apply();
        }

        private void OnStoryChanged(string key)
        {
            if (key == m_FlagKey)
            {
                Apply();
            }
        }

        private void Apply()
        {
            bool isFlagUp = m_State.GetFlag(m_FlagKey);
            m_RestorableDoor.GetState(out bool isOpen, out bool isLocked);

            if (isFlagUp)
            {
                m_IsHolding = true;

                if (isOpen != m_Open || !isLocked)
                {
                    m_RestorableDoor.RestoreState(m_Open, true);
                }

                return;
            }

            // Снимаем только свой замок: дверь, запертую не этим компонентом, не трогаем.
            if (m_IsHolding)
            {
                m_IsHolding = false;

                if (isLocked)
                {
                    m_RestorableDoor.RestoreState(isOpen, false);
                }
            }
        }

        private void OnDestroy()
        {
            if (m_State != null)
            {
                m_State.Changed -= OnStoryChanged;
            }
        }
    }
}
