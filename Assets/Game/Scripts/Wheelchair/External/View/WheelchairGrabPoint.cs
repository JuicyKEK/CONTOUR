using Game.Scripts.Contracts;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.Wheelchair.View
{
    /// <summary>
    /// Точка взаимодействия кресла-каталки: пересылает креслу E игрока. Вешается на объект с коллайдером-триггером чуть
    /// больше кресла. Коллайдер включён, только пока за кресло можно взяться; тому, кто уже держит, он не нужен.
    /// </summary>
    [JDIMonoController]
    public class WheelchairGrabPoint : WheelchairView, IInteraction, IGrabInteraction
    {
        [Tooltip("Коллайдер-триггер на этом же объекте, в который попадает взгляд игрока.")]
        [SerializeField] private Collider m_Collider;

        public ReadOnlyReactiveProperty<bool> IsGrabbed => Wheelchair.IsGrabbed;

        public void Interact()
        {
            Wheelchair.Grab();
        }

        public void Release()
        {
            Wheelchair.Release();
        }

        protected override void Bind()
        {
            Wheelchair.CanGrab
                .Subscribe(canGrab => m_Collider.enabled = canGrab)
                .AddTo(Disposables);
        }
    }
}
