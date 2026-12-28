using UnityEngine;
using UnityEngine.AI;

namespace Game.Scripts.NPC.Runtime.Core
{
    /// <summary>
    /// Держит бота на месте, пока его анимация стоит (NpcAnimatorDriver.IsHoldingBody): встаёт перед погоней, опускается после
    /// неё. Агент остаётся при своём пути и потом идёт дальше. Держит по кадру: перестали звать <see cref="Hold"/> - бот
    /// свободен со следующего.
    /// </summary>
    public sealed class NpcBodyHold
    {
        // С бега (4.5 м/с) бот встаёт за четверть секунды - пока идёт переход в стоячую анимацию.
        private const float Braking = 20f;

        private readonly NavMeshAgent m_Agent;
        private bool m_IsHeld;

        public NpcBodyHold(NavMeshAgent agent)
        {
            m_Agent = agent;
        }

        /// <summary>В начале кадра: состояние бота видит агента таким, каким его оставило.</summary>
        public void Release()
        {
            if (!m_IsHeld)
            {
                return;
            }

            m_IsHeld = false;
            NpcNavigation.SetStopped(m_Agent, false);
        }

        /// <summary>После состояния бота: оно ведёт его, а анимация стоит.</summary>
        public void Hold(float deltaTime)
        {
            if (!NpcNavigation.IsReady(m_Agent) || m_Agent.isStopped)
            {
                return;
            }

            m_IsHeld = true;
            m_Agent.isStopped = true;
            m_Agent.velocity = Vector3.MoveTowards(m_Agent.velocity, Vector3.zero, Braking * deltaTime);
        }

        /// <summary>Состояние сменилось: идти или стоять, новое решило само.</summary>
        public void Forget()
        {
            m_IsHeld = false;
        }
    }
}
