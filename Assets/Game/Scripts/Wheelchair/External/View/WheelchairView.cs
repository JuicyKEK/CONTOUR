using JuicyDI;
using R3;
using UnityEngine;

namespace Game.Scripts.Wheelchair.View
{
    /// <summary>
    /// Основа видов кресла-каталки: находит кресло (IWheelchair) выше по иерархии и подписывается на него. Наследник
    /// обязан быть помечен [JDIMonoController] - атрибут не наследуется.
    /// </summary>
    public abstract class WheelchairView : MonoBehaviour, ISequence
    {
        private readonly CompositeDisposable m_Disposables = new();

        protected IWheelchair Wheelchair { get; private set; }
        protected CompositeDisposable Disposables => m_Disposables;

        public void MethodInit()
        {
        }

        public void MethodStart()
        {
            Wheelchair = GetComponentInParent<IWheelchair>(true);

            if (Wheelchair == null)
            {
                Debug.LogWarning($"[{GetType().Name}] {name}: выше нет кресла-каталки (WheelchairController).", this);
                return;
            }

            Bind();
        }

        /// <summary>
        /// Кресло найдено - подписаться на него.
        /// </summary>
        protected abstract void Bind();

        protected virtual void OnDestroy()
        {
            m_Disposables.Dispose();
        }
    }
}
