using Game.Scripts.NPC.Runtime.Interfaces;

namespace Game.Scripts.NPC.Runtime.Core
{
    /// <summary>
    /// Время, которое бот даёт игроку пройти проверку (INpcPlayerCheck), и память о нём: игрок пропал из виду меньше чем на
    /// MemorySeconds секунд - отсчёт идёт дальше, дольше - бот его забыл.
    /// </summary>
    public sealed class NpcCheckWindow
    {
        private readonly float m_Seconds;
        private readonly float m_MemorySeconds;
        private readonly INpcWindowScale m_Scale;
        private float m_Time;

        /// <param name="seconds">Полное время, с.</param>
        /// <param name="memorySeconds">Сколько секунд бот помнит игрока, которого не видит. 0 - забывает сразу.</param>
        /// <param name="scale">Кто сокращает время (подозрение). Null - время всегда полное.</param>
        public NpcCheckWindow(float seconds, float memorySeconds = 0f, INpcWindowScale scale = null)
        {
            m_Seconds = seconds;
            m_MemorySeconds = memorySeconds;
            m_Scale = scale;
        }

        public bool IsOver => m_Time >= m_Seconds * (m_Scale?.WindowScale ?? 1f);

        public void Restart()
        {
            m_Time = 0f;
        }

        public void Tick(float deltaTime)
        {
            m_Time += deltaTime;
        }

        /// <summary>Бот не видит игрока дольше, чем помнит.</summary>
        public bool HasForgottenPlayer(NpcBlackboard blackboard)
        {
            return !blackboard.CanSeePlayer && blackboard.TimeSincePlayerLastSeen >= m_MemorySeconds;
        }
    }
}
