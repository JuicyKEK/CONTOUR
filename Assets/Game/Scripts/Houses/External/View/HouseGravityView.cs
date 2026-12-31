using Game.Scripts.Houses.Runtime.Core;
using Game.Scripts.Houses.Runtime.Data;
using Game.Scripts.Houses.Runtime.Interfaces;
using JuicyDI;
using JuicyDI.Attributes;
using UnityEngine;

namespace Game.Scripts.Houses.View
{
    /// <summary>
    /// Тяжесть наклоняется вместе с качкой - незакреплённые вещи едут по полу. Игрок и собака ходят по-своему, их она не
    /// трогает. Игрок ушёл из локации - тяжесть прежняя.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(157)]
    public class HouseGravityView : MonoBehaviour, ISequence, IUpdateSequence
    {
        [SerializeField] private HouseSwaySettingsSO m_Settings;

        [Inject] private IHouseSway m_Sway;

        private Vector3 m_UsualGravity;
        private bool m_IsTilted;

        public void MethodInit()
        {
        }

        public void MethodStart()
        {
        }

        public void CustomUpdate()
        {
            if (!m_Sway.IsActive)
            {
                Restore();
                return;
            }

            if (!m_IsTilted)
            {
                m_IsTilted = true;
                m_UsualGravity = Physics.gravity;
            }

            Physics.gravity = SwayRotation.Scale(m_Sway.Upright, m_Settings.GravityTilt) * m_UsualGravity;
        }

        private void Restore()
        {
            if (m_IsTilted)
            {
                m_IsTilted = false;
                Physics.gravity = m_UsualGravity;
            }
        }

        private void OnDisable()
        {
            Restore();
        }
    }
}
