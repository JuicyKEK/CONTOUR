using Game.Scripts.Houses.Runtime.Interfaces;
using JuicyDI;
using JuicyDI.Attributes;
using UnityEngine;

namespace Game.Scripts.Houses.View
{
    /// <summary>
    /// Мир вокруг дома (соседние дома, небо, балкон у двери, верх цепей): поворачивается вокруг точки подвеса обратно качке -
    /// кажется, что качается дом. Стоит в переходной сцене, а качку считает сцена домов: её может ещё не быть, тогда мир
    /// на месте.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(155)]
    public class OutsideWorldView : MonoBehaviour, ISequence, IUpdateSequence
    {
        [Tooltip("Что поворачивать целиком. Без галочки Static: собранное в общую сетку не повернётся.")]
        [SerializeField] private Transform m_World;
        [Tooltip("Точка подвеса дома: вокруг неё всё качается. Сама не внутри World.")]
        [SerializeField] private Transform m_Suspension;

        [Inject(IsOptional = true)] private IHouseSway m_Sway;

        private Vector3 m_StartOffset;
        private Quaternion m_StartRotation;

        public void MethodInit()
        {
            m_StartOffset = m_World.position - m_Suspension.position;
            m_StartRotation = m_World.rotation;
        }

        public void MethodStart()
        {
        }

        public void CustomUpdate()
        {
            // Сцену домов выгрузили, а ссылка ещё старая.
            var rotation = m_Sway is Object sway && sway != null ? m_Sway.OutsideRotation : Quaternion.identity;
            m_World.SetPositionAndRotation(m_Suspension.position + rotation * m_StartOffset, rotation * m_StartRotation);
        }
    }
}
