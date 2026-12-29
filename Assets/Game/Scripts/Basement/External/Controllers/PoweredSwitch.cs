using Game.Scripts.Contracts;
using Game.Scripts.InteractionHints;
using R3;
using UnityEngine;

namespace Game.Scripts.Basement.Controllers
{
    /// <summary>
    /// Рубильник или рычаг, который срабатывает только под током. Нажали E: есть питание - переключился (один раз, обратно не
    /// ходит), нет - дёрнулся и не пошёл (<see cref="Refused"/>). Что считать питанием, решает наследник. Подсказку об
    /// отказе показывает InteractionHint на этом же объекте. Ход рукоятки и звук - SwitchHandleView, SwitchSoundView.
    /// Наследник обязан быть помечен [JDIMonoController] - атрибут не наследуется.
    /// </summary>
    public abstract class PoweredSwitch : MonoBehaviour, IInteraction, IInteractionHintCondition
    {
        [Tooltip("Коллайдер, на который смотрит игрок: переключили - выключается, нажимать больше нечего. Необязательно.")]
        [SerializeField] private Collider m_Area;

        private readonly ReactiveProperty<bool> m_IsOn = new(false);
        private readonly Subject<Unit> m_Refused = new();
        private bool m_WasRefused;

        public ReadOnlyReactiveProperty<bool> IsOn => m_IsOn;

        /// <summary>Дёрнули, но питания нет.</summary>
        public Observable<Unit> Refused => m_Refused;

        /// <summary>Состояние пришло из сохранения: виды встают сразу, без движения и звука.</summary>
        public bool IsRestoringState { get; private set; }

        protected abstract bool HasPower { get; }

        public void Interact()
        {
            if (m_IsOn.Value)
            {
                return;
            }

            m_WasRefused = !HasPower;

            if (m_WasRefused)
            {
                m_Refused.OnNext(Unit.Default);
                return;
            }

            SetOn(true);
        }

        public bool CanShowHint()
        {
            return m_WasRefused;
        }

        public void RestoreState(bool isOn)
        {
            IsRestoringState = true;

            try
            {
                SetOn(isOn);
            }
            finally
            {
                IsRestoringState = false;
            }
        }

        protected virtual void OnDestroy()
        {
            m_IsOn.Dispose();
            m_Refused.Dispose();
        }

        private void SetOn(bool isOn)
        {
            m_IsOn.Value = isOn;

            if (m_Area != null)
            {
                m_Area.enabled = !isOn;
            }
        }
    }
}
