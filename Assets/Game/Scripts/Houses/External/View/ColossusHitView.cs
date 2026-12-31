using Game.Scripts.Houses.Runtime.Data;
using Game.Scripts.Houses.Runtime.Interfaces;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.Houses.View
{
    /// <summary>
    /// Основа видов удара: ладонь коснулась дома - наследник это показывает. Наследник обязан быть помечен
    /// [JDIMonoController] - атрибут не наследуется.
    /// </summary>
    public abstract class ColossusHitView : MonoBehaviour, ISequence
    {
        [Inject] private IColossusHand m_Hand;
        [Inject] private IHousesPlayerPlace m_Place;

        private readonly CompositeDisposable m_Disposables = new();

        protected IHousesPlayerPlace Place => m_Place;

        public virtual void MethodInit()
        {
        }

        public void MethodStart()
        {
            m_Hand.Impacted.Subscribe(Show).AddTo(m_Disposables);
        }

        protected abstract void Show(ColossusTarget target);

        /// <summary>Не дальше radius от игрока.</summary>
        protected bool IsNear(Component part, float radius)
        {
            return part != null && (part.transform.position - m_Place.Feet).sqrMagnitude < radius * radius;
        }

        protected virtual void OnDestroy()
        {
            m_Disposables.Dispose();
        }
    }
}
