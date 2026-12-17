using Game.Scripts.NPC.Runtime.Core;
using Game.Scripts.NPC.Runtime.Interfaces;

namespace Game.Scripts.NPC.Runtime.States
{
    /// <summary>
    /// Действие на месте (как NpcPerformState - подменяет его у бота), но пока идёт действие с ключом AlertKey (осмотр по
    /// сторонам там, где бот потерял игрока), бот следит за игроком: увидел - как при встрече (INpcPlayerCheck: проходит -
    /// спокойное поведение, нет - Notice). Остальные действия (убийство, команды) идут как раньше.
    /// </summary>
    public class NpcAlertPerformState : NpcPerformState
    {
        private readonly INpcPlayerCheck m_Check;
        private readonly string m_AlertKey;

        public NpcAlertPerformState(INpcPlayerCheck check, string alertKey)
        {
            m_Check = check;
            m_AlertKey = alertKey;
        }

        public override NpcStateId? Tick(NpcBlackboard blackboard, float deltaTime)
        {
            if (!string.IsNullOrEmpty(m_AlertKey) && blackboard.PerformKey == m_AlertKey)
            {
                var seen = NpcPlayerCheckReaction.OnPlayerSeen(blackboard, m_Check);

                if (seen.HasValue)
                {
                    return seen;
                }
            }

            return base.Tick(blackboard, deltaTime);
        }
    }
}
