using Game.Scripts.Houses.Runtime.Core;
using Game.Scripts.Houses.Runtime.Data;
using JuicyDI.Attributes;
using UnityEngine;

namespace Game.Scripts.Houses.View
{
    /// <summary>
    /// Люстра, лампа на проводе, цепочка: висит на своём пивоте (крюк) и тянется к настоящей вертикали, пока дом кренится, -
    /// со своим периодом. Удар раскачивает её сильно.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(158)]
    public class HangingPartView : SwayedPartView
    {
        private readonly DampedSwing m_Swing = new();
        private Quaternion m_StartRotation;

        public override void MethodInit()
        {
            m_StartRotation = transform.rotation;
        }

        protected override void OnHit(ColossusTarget target)
        {
            m_Swing.Push(target.Outward * (Settings.HangingHitDegrees * target.Strength * Random.Range(0.6f, 1f)));
        }

        protected override void Swing(float deltaTime)
        {
            m_Swing.Setup(Settings.HangingPeriod, Settings.HangingDecaySeconds);
            m_Swing.StepAround(SwayRotation.ToLean(Sway.Upright), deltaTime);
            m_Swing.Limit(Settings.HangingMaxDegrees);
            transform.rotation = SwayRotation.FromLean(m_Swing.Value) * m_StartRotation;
        }
    }
}
