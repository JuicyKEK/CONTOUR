using Game.Scripts.Contracts;
using Game.Scripts.InteractionHints;
using GBS;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.Pool.Controllers
{
    /// <summary>
    /// Ручка, которую включают и выключают сколько угодно раз (радио, печь сауны). Работает только под током: питания нет -
    /// щёлкает вхолостую (<see cref="Refused"/>), и подсказку об этом показывает InteractionHint на этом же объекте.
    /// Рубильник, который переключают один раз, - PoweredSwitch. Включено ли, помнит флаг сюжета.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(130)]
    public class PoweredToggle : MonoBehaviour, IInteraction, IInteractionHintCondition, ISequence
    {
        [Tooltip("Флаг сюжета: питание есть. Пусто - есть всегда.")]
        [SerializeField, StoryKey(StoryKeyKind.Flag)] private string m_PowerFlag;
        [Tooltip("Флаг сюжета: включено. Ставит и снимает сама ручка.")]
        [SerializeField, StoryKey(StoryKeyKind.Flag)] private string m_OnFlag;

        // В сцене без ядра игры сюжета нет.
        [Inject(IsOptional = true)] private IStoryState m_State;

        private readonly ReactiveProperty<bool> m_IsOn = new(false);
        private readonly Subject<Unit> m_Refused = new();
        private bool m_WasRefused;

        public ReadOnlyReactiveProperty<bool> IsOn => m_IsOn;

        /// <summary>Повернули, но питания нет.</summary>
        public Observable<Unit> Refused => m_Refused;

        private bool HasPower => string.IsNullOrEmpty(m_PowerFlag) || m_State == null || m_State.GetFlag(m_PowerFlag);

        public void MethodInit()
        {
        }

        public void MethodStart()
        {
            m_IsOn.Value = m_State != null && m_State.GetFlag(m_OnFlag);
        }

        public void Interact()
        {
            m_WasRefused = !HasPower;

            if (m_WasRefused)
            {
                m_Refused.OnNext(Unit.Default);
                return;
            }

            m_IsOn.Value = !m_IsOn.Value;
            m_State?.SetFlag(m_OnFlag, m_IsOn.Value);
        }

        public bool CanShowHint()
        {
            return m_WasRefused;
        }

        private void OnDestroy()
        {
            m_IsOn.Dispose();
            m_Refused.Dispose();
        }
    }
}
