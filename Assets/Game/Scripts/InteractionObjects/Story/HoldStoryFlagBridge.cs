using System;
using GBS;
using Game.Scripts.InteractionObjects.Controllers;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.InteractionObjects.Story
{
    /// <summary>
    /// Держит флаг сюжета равным тому, выполнено ли действие удержанием E (InteractionHold, например "стеллаж
    /// опрокинут"): сюжет ждёт флаг условием графа "Flag Is".
    /// </summary>
    [JDIMonoController]
    public class HoldStoryFlagBridge : MonoBehaviour, ISequence
    {
        [Tooltip("Действие удержанием (InteractionHold).")]
        [SerializeField] private InteractionHold m_Hold;
        [SerializeField, StoryKey(StoryKeyKind.Flag)] private string m_FlagKey;

        [Inject] private IStoryState m_State;

        private IDisposable m_Subscription;

        public void MethodInit()
        {
        }

        public void MethodStart()
        {
            // Подписка в MethodStart, а не в Start: к этому моменту JuicyDI уже прокинул IStoryState.
            if (m_Hold == null || m_Hold.IsCompleted == null || string.IsNullOrEmpty(m_FlagKey))
            {
                Debug.LogWarning($"[{nameof(HoldStoryFlagBridge)}] {name}: не назначены действие или ключ флага, " +
                                 "либо объект действия выключен.", this);
                return;
            }

            m_Subscription = m_Hold.IsCompleted.Subscribe(isCompleted => m_State?.SetFlag(m_FlagKey, isCompleted));
        }

        private void OnDestroy()
        {
            m_Subscription?.Dispose();
        }
    }
}
