using System;
using Cysharp.Threading.Tasks;
using Game.Scripts.Contracts;
using R3;
using UnityEngine;

namespace Game.Scripts.InteractionObjects.Controllers
{
    /// <summary>
    /// Действие удержанием E (повалить тяжёлый стеллаж, открутить вентиль, размотать проволоку): пока игрок держит E и
    /// объект перед ним, копится HoldProgress (0..1); за HoldDuration секунд удержания действие выполнено (IsCompleted), а
    /// ещё через Settle Delay оно подействовало (IsSettled): стеллаж лёг, проход открыт.
    /// Только состояние: как объект при этом выглядит и звучит, решают виды, подписанные на него (у стеллажа -
    /// InteractionHoldTiltView, InteractionHoldFallView, InteractionHoldSound). Нажатие E проходит как обычное
    /// взаимодействие - слушатель на объекте (IInteractionListener) узнаёт, что игрок взялся.
    /// </summary>
    public class InteractionHold : MonoBehaviour, IInteraction, IHoldInteraction
    {
        // На выключенном объекте (этажи комплекса в билде загружаются выключенными) Awake ещё не было, а на состояние уже
        // подписываются: свойство создаёт его само.
        public ReadOnlyReactiveProperty<float> HoldProgress
        {
            get
            {
                EnsureState();
                return m_HoldProgress;
            }
        }

        public ReadOnlyReactiveProperty<bool> IsHolding
        {
            get
            {
                EnsureState();
                return m_IsHolding;
            }
        }

        public ReadOnlyReactiveProperty<bool> IsCompleted
        {
            get
            {
                EnsureState();
                return m_IsCompleted;
            }
        }

        /// <summary>
        /// Действие выполнено и подействовало: предмет лёг, по нему и за него можно пройти. Из сохранения и на старте -
        /// сразу вместе с IsCompleted.
        /// </summary>
        public ReadOnlyReactiveProperty<bool> IsSettled
        {
            get
            {
                EnsureState();
                return m_IsSettled;
            }
        }

        /// <summary>
        /// Идёт RestoreState: виды, получив в этот момент изменение состояния, должны сразу встать в нужное положение -
        /// без анимации и звука.
        /// </summary>
        public bool IsRestoringState => m_IsRestoringState;

        public float LookLimitLeft => m_LookLimitLeft;
        public float LookLimitRight => m_LookLimitRight;

        [Tooltip("Сколько секунд держать E, чтобы действие выполнилось.")]
        [SerializeField, Min(0.1f)] private float m_HoldDuration = 12f;

        [Tooltip("Отпустили E, не доделав, - всё сначала (стеллаж встаёт обратно). Выключено - в следующий раз " +
                 "продолжается с того же места (вентиль остаётся приоткрученным).")]
        [SerializeField] private bool m_ResetOnRelease;

        [Tooltip("Через сколько секунд после выполнения действие подействовало: предмет лёг, проход открыт (у стеллажа - " +
                 "время опрокидывания в InteractionHoldFallView).")]
        [SerializeField, Min(0f)] private float m_SettleDelay = 0.9f;

        [Tooltip("Действие уже выполнено с самого начала.")]
        [SerializeField] private bool m_IsCompletedOnStart;

        [Tooltip("Пока держат E, игрок может повернуть голову влево не дальше стольких градусов от направления, " +
                 "в котором начал (дальше - пока не отпустит E или действие не выполнится).")]
        [SerializeField, Range(0f, 180f)] private float m_LookLimitLeft = 45f;

        [Tooltip("...и вправо - не дальше стольких градусов.")]
        [SerializeField, Range(0f, 180f)] private float m_LookLimitRight = 30f;

        private ReactiveProperty<float> m_HoldProgress;
        private ReactiveProperty<bool> m_IsHolding;
        private ReactiveProperty<bool> m_IsCompleted;
        private ReactiveProperty<bool> m_IsSettled;
        private bool m_IsRestoringState;

        private void Awake()
        {
            EnsureState();
        }

        /// <summary>
        /// Состояние создаётся один раз: сохранённое состояние может прийти раньше Awake (объект выключен), и Awake не
        /// должен затереть его стартовыми значениями.
        /// </summary>
        private void EnsureState()
        {
            m_HoldProgress ??= new ReactiveProperty<float>(m_IsCompletedOnStart ? 1f : 0f);
            m_IsHolding ??= new ReactiveProperty<bool>(false);
            m_IsCompleted ??= new ReactiveProperty<bool>(m_IsCompletedOnStart);
            m_IsSettled ??= new ReactiveProperty<bool>(m_IsCompletedOnStart);
        }

        /// <summary>
        /// Нажатие E: само по себе ничего не делает - действие идёт, пока E держат (HoldTick).
        /// </summary>
        public void Interact()
        {
        }

        public void HoldTick(float deltaTime)
        {
            EnsureState();

            if (m_IsCompleted.Value)
            {
                return;
            }

            m_IsHolding.Value = true;
            m_HoldProgress.Value = Mathf.Min(1f, m_HoldProgress.Value + deltaTime / m_HoldDuration);

            if (m_HoldProgress.Value >= 1f)
            {
                m_IsHolding.Value = false;
                m_IsCompleted.Value = true;
                SettleAsync().Forget();
            }
        }

        public void HoldEnd()
        {
            EnsureState();
            m_IsHolding.Value = false;

            if (m_ResetOnRelease && !m_IsCompleted.Value)
            {
                m_HoldProgress.Value = 0f;
            }
        }

        /// <summary>
        /// Ставит сохранённое состояние (после загрузки локации) - без анимации и звука.
        /// </summary>
        public void RestoreState(bool isCompleted)
        {
            EnsureState();
            m_IsRestoringState = true;

            try
            {
                m_IsHolding.Value = false;
                m_HoldProgress.Value = isCompleted ? 1f : 0f;
                m_IsCompleted.Value = isCompleted;
                m_IsSettled.Value = isCompleted;
            }
            finally
            {
                m_IsRestoringState = false;
            }
        }

        private async UniTaskVoid SettleAsync()
        {
            bool isCanceled = await UniTask
                .Delay(TimeSpan.FromSeconds(m_SettleDelay), cancellationToken: destroyCancellationToken)
                .SuppressCancellationThrow();

            // Пока предмет падал, из сохранения могло прийти, что он стоит.
            if (!isCanceled && m_IsCompleted.Value)
            {
                m_IsSettled.Value = true;
            }
        }
    }
}
