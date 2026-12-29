using Game.Scripts.Workshop.Runtime.Data;
using GBS;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.Workshop.Controllers
{
    /// <summary>
    /// Кодовый замок: цифры набирают кнопками (<see cref="CodeLockButton"/>), на последней код проверяется сам. Неверный -
    /// отказ, и набор стирается; верный - ставится флаг сюжета, дверь открывает граф. Бросили набирать - цифры гаснут.
    /// Код лежит в <see cref="DoorCodeSO"/>; пока он пуст, верного нет. Игрок ещё не мог узнать код (флаг Known Flag не
    /// поднят) - верный код для него ничем не отличается от неверного: тот же отказ.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(130)]
    public class CodeLock : MonoBehaviour, ISequence, IUpdateSequence
    {
        [SerializeField] private DoorCodeSO m_Code;
        [Tooltip("Флаг сюжета: код набран верно.")]
        [SerializeField, StoryKey(StoryKeyKind.Flag)] private string m_AcceptedFlag;
        [Tooltip("Флаг сюжета: игрок узнал код. Пока его нет, верный код отвергается как любой другой. Пусто - принимается всегда.")]
        [SerializeField, StoryKey(StoryKeyKind.Flag)] private string m_KnownFlag;
        [Tooltip("Сколько цифр в коде.")]
        [SerializeField, Range(1, 8)] private int m_Length = 4;
        [Tooltip("Сколько секунд видны набранные цифры, когда код неверный. Кнопки в это время не нажимаются.")]
        [SerializeField, Min(0.1f)] private float m_RejectDuration = 1.1f;
        [Tooltip("Через сколько секунд без нажатий набор стирается.")]
        [SerializeField, Min(1f)] private float m_ForgetDelay = 12f;

        // В сцене без ядра игры сюжета нет.
        [Inject(IsOptional = true)] private IStoryState m_State;

        private readonly ReactiveProperty<string> m_Input = new(string.Empty);
        private readonly ReactiveProperty<bool> m_IsAccepted = new(false);
        private readonly Subject<Unit> m_Rejected = new();
        private bool m_IsRejecting;
        private float m_ClearTime;

        /// <summary>Набранные цифры.</summary>
        public ReadOnlyReactiveProperty<string> Input => m_Input;
        public ReadOnlyReactiveProperty<bool> IsAccepted => m_IsAccepted;

        /// <summary>Код неверный.</summary>
        public Observable<Unit> Rejected => m_Rejected;

        private bool IsCodeKnown => string.IsNullOrEmpty(m_KnownFlag) || m_State == null || m_State.GetFlag(m_KnownFlag);

        public void MethodInit()
        {
        }

        public void MethodStart()
        {
            if (m_State != null && m_State.GetFlag(m_AcceptedFlag))
            {
                m_Input.Value = m_Code.Code;
                m_IsAccepted.Value = true;
            }
        }

        /// <summary>Нажали кнопку с цифрой. false - кнопка сейчас ничего не меняет.</summary>
        public bool Press(int digit)
        {
            if (m_IsAccepted.Value || m_IsRejecting)
            {
                return false;
            }

            m_Input.Value += digit;
            m_ClearTime = Time.time + m_ForgetDelay;

            if (m_Input.Value.Length >= m_Length)
            {
                Check();
            }

            return true;
        }

        public void CustomUpdate()
        {
            if (m_IsAccepted.Value || m_Input.Value.Length == 0 || Time.time < m_ClearTime)
            {
                return;
            }

            m_IsRejecting = false;
            m_Input.Value = string.Empty;
        }

        private void Check()
        {
            if (IsCodeKnown && m_Code.IsRight(m_Input.Value))
            {
                m_IsAccepted.Value = true;
                m_State?.SetFlag(m_AcceptedFlag, true);
                return;
            }

            m_IsRejecting = true;
            m_ClearTime = Time.time + m_RejectDuration;
            m_Rejected.OnNext(Unit.Default);
        }

        private void OnDestroy()
        {
            m_Input.Dispose();
            m_IsAccepted.Dispose();
            m_Rejected.Dispose();
        }
    }
}
