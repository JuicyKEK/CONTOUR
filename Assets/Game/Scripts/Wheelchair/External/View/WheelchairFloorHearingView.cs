using Game.Scripts.Audio;
using Game.Scripts.Contracts;
using JuicyDI;
using JuicyDI.Attributes;
using UnityEngine;

namespace Game.Scripts.Wheelchair.View
{
    /// <summary>
    /// Кресло-каталку с монстром слышно с других этажей так же, как ботов: все источники звука этого объекта и ниже (голос,
    /// качение, скрип, удары, руки) - по правилу <see cref="FloorHearing"/>.
    /// </summary>
    [JDIMonoController]
    public class WheelchairFloorHearingView : WheelchairView, IUpdateSequence
    {
        [Tooltip("Слышно ли кресло с других этажей.")]
        [SerializeField] private FloorHearingSettings m_FloorHearing = new();

        [Inject] private IPlayerLocator m_PlayerLocator;

        private FloorHearing m_Hearing;

        protected override void Bind()
        {
            m_Hearing = new FloorHearing();

            foreach (var source in GetComponentsInChildren<AudioSource>(true))
            {
                m_Hearing.Add(source);
            }
        }

        public void CustomUpdate()
        {
            var player = m_PlayerLocator?.PlayerTransform;

            if (m_Hearing != null && player != null)
            {
                m_Hearing.Update(m_FloorHearing, transform.position.y - player.position.y);
            }
        }
    }
}
