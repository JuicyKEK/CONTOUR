using System;
using Game.Scripts.Wheelchair.Core;
using JuicyDI;
using JuicyDI.Attributes;
using UnityEngine;

namespace Game.Scripts.Wheelchair.View
{
    /// <summary>
    /// Колёса кресла-каталки: крутятся от того, насколько кресло сдвинулось, кто бы его ни двигал. Передние поворачиваются
    /// по ходу. Аниматор колёса не трогает.
    /// </summary>
    [JDIMonoController]
    public class WheelchairWheelsView : WheelchairView, IUpdateSequence
    {
        [Header("Большие колёса")]
        [Tooltip("Wheel_L и Wheel_R: крутятся вокруг своей X.")]
        [SerializeField] private Transform[] m_Wheels = Array.Empty<Transform>();
        [Tooltip("Радиус, м.")]
        [SerializeField, Min(0.01f)] private float m_WheelRadius = 0.304f;

        [Header("Передние колёса")]
        [Tooltip("CasterFork_L и CasterFork_R: поворачиваются вокруг своей Y.")]
        [SerializeField] private Transform[] m_CasterForks = Array.Empty<Transform>();
        [Tooltip("CasterWheel_L и CasterWheel_R - в том же порядке, что вилки.")]
        [SerializeField] private Transform[] m_CasterWheels = Array.Empty<Transform>();
        [Tooltip("Радиус, м.")]
        [SerializeField, Min(0.01f)] private float m_CasterRadius = 0.0705f;
        [Tooltip("За сколько метров пути вилка поворачивается по ходу (примерно на две трети).")]
        [SerializeField, Min(0.01f)] private float m_CasterTurnPath = 0.12f;

        private WheelchairWheel[] m_RollingWheels = Array.Empty<WheelchairWheel>();
        private WheelchairTrack[] m_WheelTracks = Array.Empty<WheelchairTrack>();
        private WheelchairCaster[] m_Casters = Array.Empty<WheelchairCaster>();
        private Transform m_Chair;

        protected override void Bind()
        {
            m_Chair = ((Component)Wheelchair).transform;
            m_RollingWheels = Array.ConvertAll(m_Wheels, wheel => new WheelchairWheel(wheel, m_WheelRadius));
            m_WheelTracks = Array.ConvertAll(m_Wheels, wheel => new WheelchairTrack(wheel));
            m_Casters = new WheelchairCaster[Mathf.Min(m_CasterForks.Length, m_CasterWheels.Length)];

            for (int i = 0; i < m_Casters.Length; i++)
            {
                m_Casters[i] = new WheelchairCaster(m_CasterForks[i], new WheelchairWheel(m_CasterWheels[i], m_CasterRadius), m_CasterTurnPath);
            }
        }

        public void CustomUpdate()
        {
            if (!isActiveAndEnabled)
            {
                return;
            }

            for (int i = 0; i < m_RollingWheels.Length; i++)
            {
                m_RollingWheels[i].Roll(m_WheelTracks[i].Advance(), m_Chair.forward);
            }

            foreach (var caster in m_Casters)
            {
                caster.Roll();
            }
        }
    }
}
