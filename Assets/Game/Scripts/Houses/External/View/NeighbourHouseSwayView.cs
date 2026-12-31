using Game.Scripts.Houses.Runtime.Core;
using Game.Scripts.Houses.Runtime.Data;
using JuicyDI;
using JuicyDI.Attributes;
using UnityEngine;

namespace Game.Scripts.Houses.View
{
    /// <summary>
    /// Соседний дом на цепях: качается сам по себе, всегда, и в своё время. Поворачивается относительно родителя, поэтому
    /// общая качка мира (OutsideWorldView) складывается с его собственной.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(155)]
    public class NeighbourHouseSwayView : MonoBehaviour, ISequence, IUpdateSequence
    {
        [SerializeField] private HouseSwaySettingsSO m_Settings;
        [Tooltip("За что дом подвешен (верх цепей). Пусто - точка на Suspension Height выше этого объекта.")]
        [SerializeField] private Transform m_Suspension;
        [Tooltip("Высота подвеса над этим объектом, м, если точка не назначена.")]
        [SerializeField, Min(0f)] private float m_SuspensionHeight = 30f;
        [Tooltip("Во сколько раз сильнее или слабее общих настроек.")]
        [SerializeField, Range(0f, 3f)] private float m_Scale = 1f;

        private SwayPendulum m_Pendulum;
        private Vector3 m_Pivot;
        private Vector3 m_StartOffset;
        private Quaternion m_StartRotation;

        public void MethodInit()
        {
            // Место дома - его сдвиг во времени: соседи не качаются в такт.
            var place = transform.position;
            m_Pendulum = new SwayPendulum(m_Settings.Neighbour, Mathf.Abs(place.x * 1.37f + place.z * 2.11f));

            var pivot = m_Suspension != null ? m_Suspension.position : place + Vector3.up * m_SuspensionHeight;
            m_Pivot = transform.parent != null ? transform.parent.InverseTransformPoint(pivot) : pivot;
            m_StartOffset = transform.localPosition - m_Pivot;
            m_StartRotation = transform.localRotation;
        }

        public void MethodStart()
        {
        }

        public void CustomUpdate()
        {
            m_Pendulum.Step(Time.deltaTime);
            var sway = m_Pendulum.GetLean(m_Scale) * m_Pendulum.GetTwist(m_Scale);
            transform.SetLocalPositionAndRotation(m_Pivot + sway * m_StartOffset, sway * m_StartRotation);
        }
    }
}
