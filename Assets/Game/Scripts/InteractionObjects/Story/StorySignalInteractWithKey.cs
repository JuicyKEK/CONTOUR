using System;
using GBS;
using Game.Scripts.InteractionObjects.Interfaces;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.InteractionObjects.Story
{
    /// <summary>
    /// Сообщает сюжету, что взаимодействие с предметом удалось (IInteractWithKey.InteractAction на том же объекте):
    /// например, банку бросили в мусоропровод. Нажатие E без нужного предмета в руках сюжету не сообщается.
    /// </summary>
    [JDIMonoController]
    public class StorySignalInteractWithKey : MonoBehaviour, ISequence
    {
        [Tooltip("Ключ сигнала или флага сюжета.")]
        [SerializeField, StoryKey] private string m_Key;

        [Tooltip("Что записать в состояние сюжета, когда взаимодействие удалось.")]
        [SerializeField] private StorySignalInteract.StoryWrite m_Write = StorySignalInteract.StoryWrite.RaiseSignal;

        [Tooltip("Срабатывать только на первое удачное взаимодействие (до перезагрузки сцены).")]
        [SerializeField] private bool m_Once;

        [Inject] private IStoryState m_State;

        private IDisposable m_Subscription;
        private bool m_IsTriggered;

        public void MethodInit()
        {
        }

        public void MethodStart()
        {
            if (!TryGetComponent(out IInteractWithKey interactWithKey))
            {
                Debug.LogWarning($"[Story] {nameof(StorySignalInteractWithKey)} '{name}': на объекте нет IInteractWithKey.", this);
                return;
            }

            m_Subscription = interactWithKey.InteractAction.Subscribe(_ => WriteStory());
        }

        private void WriteStory()
        {
            if (m_Once && m_IsTriggered)
            {
                return;
            }

            if (m_State == null || string.IsNullOrEmpty(m_Key))
            {
                Debug.LogWarning($"[Story] {nameof(StorySignalInteractWithKey)} '{name}': нет состояния сюжета или не задан ключ - " +
                                 $"'{m_Key}' не записан.", this);
                return;
            }

            m_IsTriggered = true;

            switch (m_Write)
            {
                case StorySignalInteract.StoryWrite.RaiseSignal:
                    m_State.RaiseSignal(m_Key);
                    break;

                case StorySignalInteract.StoryWrite.SetFlagTrue:
                    m_State.SetFlag(m_Key, true);
                    break;

                case StorySignalInteract.StoryWrite.SetFlagFalse:
                    m_State.SetFlag(m_Key, false);
                    break;
            }
        }

        private void OnDestroy()
        {
            m_Subscription?.Dispose();
        }
    }
}
