using Game.Scripts.Houses.Runtime.Data;
using JuicyDI.Attributes;
using Unity.Cinemachine;
using UnityEngine;

namespace Game.Scripts.Houses.View
{
    /// <summary>
    /// Камера игрока сильно трясётся от удара: толчок Cinemachine Impulse из места удара, как от шагов Flesh
    /// (NpcStepImpulseView). Форма, длительность и затухание с расстоянием - в CinemachineImpulseSource. Резкий удар и долгая
    /// дрожь после него - два таких объекта.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(153)]
    public class ColossusHitImpulseView : ColossusHitView
    {
        [SerializeField] private CinemachineImpulseSource m_Impulse;
        [Tooltip("Сила толчка при ударе в полную силу.")]
        [SerializeField, Min(0f)] private float m_Force = 6f;

        protected override void Show(ColossusTarget target)
        {
            // Толчок - туда, куда ушёл дом, и вниз.
            var direction = (-target.Outward + Vector3.down).normalized;
            m_Impulse.GenerateImpulseAtPositionWithVelocity(target.Point, direction * (m_Force * target.Strength));
        }
    }
}
