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
    public class WheelchairGrabPoint : WheelchairView, IInteraction, IGrabInteraction, IInteractionReach
    {
        [Tooltip("Коллайдер-триггер на этом же объекте, в который попадает взгляд игрока.")]
        [SerializeField] private Collider m_Collider;
        [Tooltip("С какого расстояния от глаз до этого коллайдера загорается прицел, м. Можно ли взяться, решает " +
                 "WheelchairController (Grab Distance, Grab Angle).")]
        [SerializeField, Min(0f)] private float m_Reach = 2.5f;

        public ReadOnlyReactiveProperty<bool> IsGrabbed => Wheelchair.IsGrabbed;
        public float Reach => m_Reach;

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
