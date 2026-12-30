using System;
using Game.Scripts.InfectionZone.External.Controllers;
using Game.Scripts.InteractionHints;
using GBS;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.Lab.Story
{
    /// <summary>
    /// Сообщает сюжету, что аномалию очистили (<see cref="InfectionCleanupObject"/>): граф ждёт флаг условием "Flag Is".
    /// Обратно флаг не снимается: проход, открытый однажды, так и открыт.
    /// Подсказка «чем чистить» (InteractionHint рядом) видна, только пока не очистили.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(150)]
    public class CleanupStoryFlagBridge : MonoBehaviour, ISequence, IInteractionHintCondition
    {
        [SerializeField] private InfectionCleanupObject m_Cleanup;
        [SerializeField, StoryKey(StoryKeyKind.Flag)] private string m_FlagKey;

        // В сцене без ядра игры сюжета нет.
        [Inject(IsOptional = true)] private IStoryState m_State;

        private IDisposable m_Subscription;

        public void MethodInit()
        {
        }

        public void MethodStart()
        {
            m_Subscription = m_Cleanup.IsCleaned.Where(isCleaned => isCleaned).Subscribe(_ => m_State?.SetFlag(m_FlagKey, true));
        }

        public bool CanShowHint()
        {
            return !m_Cleanup.IsCleaned.CurrentValue;
        }

        private void Reset()
        {
            m_Cleanup = GetComponent<InfectionCleanupObject>();
        }

        private void OnDestroy()
        {
            m_Subscription?.Dispose();
        }
    }
}
