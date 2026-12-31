using Game.Scripts.Houses.Runtime.Data;
using Game.Scripts.Houses.Runtime.Interfaces;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.Houses.View
{
    /// <summary>
    /// Основа для частей дома, которые качаются сами (люстра, створка): удар их дёргает, наклон тянет. Наследник решает, как
    /// именно они двигаются, и обязан быть помечен [JDIMonoController] - атрибут не наследуется.
    /// </summary>
    public abstract class SwayedPartView : MonoBehaviour, ISequence, IUpdateSequence
    {
        // Долгий кадр не должен разогнать качание.
        private const float MaxStep = 0.05f;

        [SerializeField] private HouseSwaySettingsSO m_Settings;

        [Inject] private IHouseSway m_Sway;
        [Inject(IsOptional = true)] private IColossusHand m_Hand;

        private readonly CompositeDisposable m_Disposables = new();

        protected HouseSwaySettingsSO Settings => m_Settings;
        protected IHouseSway Sway => m_Sway;

        public virtual void MethodInit()
        {
        }

        public void MethodStart()
        {
            m_Hand?.Impacted.Subscribe(OnHit).AddTo(m_Disposables);
        }

        public void CustomUpdate()
        {
            if (m_Sway.IsActive && isActiveAndEnabled)
            {
                Swing(Mathf.Min(Time.deltaTime, MaxStep));
            }
        }

        /// <summary>Ладонь ударила по дому.</summary>
        protected abstract void OnHit(ColossusTarget target);

        /// <summary>Очередной шаг качания.</summary>
        protected abstract void Swing(float deltaTime);

        protected virtual void OnDestroy()
        {
            m_Disposables.Dispose();
        }
    }
}
