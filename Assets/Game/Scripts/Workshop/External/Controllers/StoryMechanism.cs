using GBS;
using JuicyDI;
using JuicyDI.Attributes;
using UnityEngine;

namespace Game.Scripts.Workshop.Controllers
{
    /// <summary>
    /// Механизм, который по велению сюжета один раз отрабатывает и остаётся в конечном положении (кран поднял плиту, вагон
    /// откатился). Граф вызывает реакцию сцены (<see cref="Play"/>) и рядом ставит флаг. Флаг уже поднят, когда сцену
    /// загрузили, - механизм сразу стоит в конечном положении, без движения и звука.
    /// Наследник обязан быть помечен [JDIMonoController] - атрибут не наследуется.
    /// </summary>
    public abstract class StoryMechanism : MonoBehaviour, ISequence
    {
        [Tooltip("Флаг графа: механизм уже отработал.")]
        [SerializeField, StoryKey(StoryKeyKind.Flag)] private string m_DoneFlag;

        // В сцене без ядра игры сюжета нет.
        [Inject(IsOptional = true)] private IStoryState m_State;

        /// <summary>Отработал или работает: второй раз не запустится.</summary>
        public bool IsStarted { get; private set; }

        public virtual void MethodInit()
        {
        }

        public void MethodStart()
        {
            if (m_State == null || !m_State.GetFlag(m_DoneFlag))
            {
                return;
            }

            IsStarted = true;
            SetFinished();
        }

        /// <summary>Отработать (реакция сцены). После загрузки граф вызывает её снова - уже сделанное не повторяется.</summary>
        public void Play()
        {
            if (IsStarted)
            {
                return;
            }

            IsStarted = true;
            PlayMotion();
        }

        /// <summary>Отработать с движением и звуком.</summary>
        protected abstract void PlayMotion();

        /// <summary>Сразу встать в конечное положение.</summary>
        protected abstract void SetFinished();
    }
}
