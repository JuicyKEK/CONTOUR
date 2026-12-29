using Game.Scripts.NPC.Runtime.Core;
using Game.Scripts.NPC.Runtime.Interfaces;

namespace Game.Scripts.NPC.Behaviours.Flesh
{
    /// <summary>
    /// Что Flesh_3 видит и что делает, заметив игрока, - общее для всех его состояний. Зрение - штатное NpcPerception
    /// (конус, дальность, луч в голову и грудь игрока по его нынешней высоте) и FleshSight поверх него: присевшего за
    /// укрытием не видит. Игрок за границей морозильника - его как будто нет. Не видит, но слышит бег (слух включён) -
    /// бежит на звук. Каждое состояние Flesh тикает между BeginLook и EndLook.
    /// </summary>
    public sealed class FleshSenses
    {
        private readonly FleshArena m_Arena;
        private readonly FleshSight m_Sight;
        private readonly INpcHearing m_Hearing;

        /// <param name="hearing">Слух. Null - не слышит.</param>
        public FleshSenses(FleshArena arena, FleshSight sight, INpcHearing hearing)
        {
            m_Arena = arena;
            m_Sight = sight;
            m_Hearing = hearing;
        }

        /// <summary>Игрок присел за укрытием, и Flesh его не видит, хотя штатное зрение видит голову (для отладки).</summary>
        public bool IsPlayerHidingCrouched => m_Sight.IsHidingCrouched;

        /// <summary>Начало тика состояния: в NpcBlackboard - что видит Flesh.</summary>
        public void BeginLook(NpcBlackboard blackboard)
        {
            m_Sight.Begin(blackboard);
        }

        /// <summary>Конец тика состояния (см. FleshSight.End).</summary>
        public void EndLook(NpcBlackboard blackboard)
        {
            m_Sight.End(blackboard);
        }

        /// <summary>Бот видит игрока, и тот в морозильнике.</summary>
        public bool CanSeeHuntable(NpcBlackboard blackboard)
        {
            return blackboard.CanSeePlayer && blackboard.PlayerTransform != null
                                           && m_Arena.Contains(blackboard.PlayerTransform.position);
        }

        /// <summary>Видит игрока в морозильнике - Chase; услышал его там - GoToLastSeen (место звука); иначе null.</summary>
        public NpcStateId? React(NpcBlackboard blackboard)
        {
            if (CanSeeHuntable(blackboard))
            {
                return NpcStateId.Chase;
            }

            if (m_Hearing == null || blackboard.CanSeePlayer || !m_Hearing.TryHear(out var place) || !m_Arena.Contains(place))
            {
                return null;
            }

            blackboard.LastKnownPlayerPosition = place;
            blackboard.HasLastKnownPlayerPosition = true;
            blackboard.Controller.LogDebug("услышал бег игрока - бежит на звук");
            return NpcStateId.GoToLastSeen;
        }
    }
}
