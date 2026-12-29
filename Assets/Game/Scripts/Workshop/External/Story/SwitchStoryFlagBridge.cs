using System;
using Game.Scripts.Basement.Controllers;
using GBS;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.Workshop.Story
{
    /// <summary>
    /// Держит флаг сюжета равным тому, переключён ли рубильник или рычаг (PoweredSwitch): граф ждёт флаг условием "Flag Is".
    /// То же, что HoldStoryFlagBridge для действия удержанием.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(150)]
    public class SwitchStoryFlagBridge : MonoBehaviour, ISequence
    {
        [SerializeField] private PoweredSwitch m_Switch;
        [SerializeField, StoryKey(StoryKeyKind.Flag)] private string m_FlagKey;

        // В сцене без ядра игры сюжета нет.
        [Inject(IsOptional = true)] private IStoryState m_State;

        private IDisposable m_Subscription;

        public void MethodInit()
        {
        }

        public void MethodStart()
        {
            m_Subscription = m_Switch.IsOn.Subscribe(isOn => m_State?.SetFlag(m_FlagKey, isOn));
        }

        private void OnDestroy()
        {
            m_Subscription?.Dispose();
        }
    }
}
