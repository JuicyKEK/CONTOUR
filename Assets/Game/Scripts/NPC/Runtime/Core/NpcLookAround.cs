using Game.Scripts.NPC.Runtime.Controllers;
using UnityEngine;

namespace Game.Scripts.NPC.Runtime.Core
{
    /// <summary>
    /// Осмотреться: пока идёт начатое действие на месте, корпус бота поворачивается влево-вправо от исходного поворота.
    /// </summary>
    public sealed class NpcLookAround
    {
        private const float MinPeriod = 0.5f;

        private readonly NpcController m_Npc;

        // Номер действия, во время которого бот осматривается; 0 - не осматривается.
        private int m_ActionSerial;
        private Quaternion m_Rotation;
        private float m_Angle;
        private float m_Period;
        private float m_Time;

        public NpcLookAround(NpcController npc)
        {
            m_Npc = npc;
        }

        /// <summary>
        /// Поворачиваться на angle градусов в обе стороны (туда и обратно за period секунд), пока идёт только что начатое
        /// действие бота.
        /// </summary>
        public void Start(float angle, float period)
        {
            m_ActionSerial = m_Npc.ActionSerial;
            m_Rotation = Quaternion.Euler(0f, m_Npc.transform.eulerAngles.y, 0f);
            m_Angle = angle;
            m_Period = Mathf.Max(MinPeriod, period);
            m_Time = 0f;
        }

        public void Tick(float deltaTime)
        {
            if (m_ActionSerial == 0)
            {
                return;
            }

            // Осмотр кончился или его перебила другая команда.
            if (m_Npc.ActionSerial != m_ActionSerial || m_Npc.CurrentState != NpcStateId.Perform)
            {
                m_ActionSerial = 0;
                return;
            }

            m_Time += deltaTime;
            float yaw = m_Angle * Mathf.Sin(m_Time * 2f * Mathf.PI / m_Period);
            m_Npc.transform.rotation = m_Rotation * Quaternion.Euler(0f, yaw, 0f);
        }
    }
}
