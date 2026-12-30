using Game.Scripts.NPC.Runtime.Controllers;
using JuicyDI;
using JuicyDI.Attributes;
using Unity.Cinemachine;
using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.Common.View
{
    /// <summary>
    /// Камера игрока вздрагивает от бега монстра: на каждый беговой шаг бота (NpcController.FootstepCount) - один толчок
    /// Cinemachine Impulse из места бота. Как толчок слабеет с расстоянием, задано в CinemachineImpulseSource; принимает его
    /// CinemachineImpulseListener на камере игрока. Шаги шагом толчка не дают, пока игрок схвачен - тоже: в убийстве своя
    /// камера. Компонента на боте нет - толчков нет.
    /// </summary>
    [JDIMonoController]
    public class NpcStepImpulseView : MonoBehaviour, ISequence, IUpdateSequence
    {
        [Tooltip("Бот (NpcController). Пусто - ищется на этом объекте и выше.")]
        [SerializeField] private NpcController m_Npc;

        [Tooltip("Источник толчка: форма, длительность, затухание с расстоянием. Пусто - ищется на этом объекте.")]
        [SerializeField] private CinemachineImpulseSource m_Impulse;

        [Tooltip("Сила толчка у самого монстра, дальше она слабеет с расстоянием.")]
        [SerializeField, Min(0f)] private float m_Force = 1f;

        private int m_LastFootstepCount;

        /// <summary>Сколько толчков было (для проверок).</summary>
        public int ImpulseCount { get; private set; }

        public void MethodInit()
        {
        }

        public void MethodStart()
        {
            if (m_Npc == null)
            {
                m_Npc = GetComponentInParent<NpcController>();
            }

            if (m_Impulse == null)
            {
                m_Impulse = GetComponent<CinemachineImpulseSource>();
            }

            if (m_Npc == null || m_Impulse == null)
            {
                Debug.LogWarning($"[NPC] '{name}': у NpcStepImpulseView нет бота (NpcController) или источника толчка (CinemachineImpulseSource) - камера от шагов не трясётся.", this);
                return;
            }

            m_LastFootstepCount = m_Npc.FootstepCount;
        }

        public void CustomUpdate()
        {
            if (m_Npc == null || m_Impulse == null)
            {
                return;
            }

            int count = m_Npc.FootstepCount;

            if (count == m_LastFootstepCount)
            {
                return;
            }

            // Шаг учтён и без толчка - иначе толчок пришёл бы с опозданием.
            m_LastFootstepCount = count;

            if (!isActiveAndEnabled || !m_Npc.IsLastFootstepRunning || m_Npc.IsPlayerCaptured)
            {
                return;
            }

            m_Impulse.GenerateImpulseAtPositionWithVelocity(m_Npc.BodyPosition, Vector3.down * m_Force);
            ImpulseCount++;
        }
    }
}
