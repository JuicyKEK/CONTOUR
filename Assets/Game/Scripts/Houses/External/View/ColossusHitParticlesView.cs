using Game.Scripts.Houses.Runtime.Data;
using JuicyDI.Attributes;
using UnityEngine;

namespace Game.Scripts.Houses.View
{
    /// <summary>
    /// Пыль и куски штукатурки из-под ладони: этот объект переносится в точку удара, ось Z - от стены наружу.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(153)]
    public class ColossusHitParticlesView : ColossusHitView
    {
        [Tooltip("Система частиц с дочерними.")]
        [SerializeField] private ParticleSystem m_Particles;

        protected override void Show(ColossusTarget target)
        {
            transform.SetPositionAndRotation(target.Point, Quaternion.LookRotation(target.Outward, Vector3.up));
            m_Particles.Play(true);
        }
    }
}
