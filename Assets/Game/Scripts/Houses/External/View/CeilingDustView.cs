using Game.Scripts.Houses.Runtime.Data;
using JuicyDI.Attributes;
using UnityEngine;

namespace Game.Scripts.Houses.View
{
    /// <summary>
    /// От удара с потолка сыплется пыль и крошка: частицы под этим объектом - те, что недалеко от игрока.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(153)]
    public class CeilingDustView : ColossusHitView
    {
        [SerializeField] private ColossusHandSettingsSO m_Settings;

        private ParticleSystem[] m_Particles;

        public override void MethodInit()
        {
            m_Particles = GetComponentsInChildren<ParticleSystem>(true);
        }

        protected override void Show(ColossusTarget target)
        {
            foreach (var particles in m_Particles)
            {
                if (IsNear(particles, m_Settings.DustRadius))
                {
                    particles.Play(false);
                }
            }
        }
    }
}
