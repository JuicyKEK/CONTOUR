using Game.Scripts.NPC.Runtime.Core;
using Game.Scripts.NPC.Runtime.Interfaces;
using Game.Scripts.NPC.Runtime.States;

namespace Game.Scripts.NPC.Behaviours.HoleFace
{
    /// <summary>
    /// Поиск HoleFace (подменяет стандартный Search) - тот же поиск вокруг места, где бот видел игрока (точки в радиусе
    /// поиска, осмотр на каждой), в двух видах:
    ///  - после погони (бот агрессивен): увидел игрока - ждёт, как любой бот в поиске (SearchNoticeSeconds типа), и, если всё
    ///    ещё видит его, снова погоня; не видел его LoseAfterSeconds секунд - потерял:
    ///    агрессия снимается, бот бежит туда, где видел игрока последним (GoToLastSeen: осмотр, потом спокойный поиск);
    ///  - спокойный (тщательный обход небольшой области): CalmSearchSeconds секунд, потом обычный обход; увидел игрока -
    ///    как при встрече (INpcPlayerCheck); не видит, но услышал его - бежит на звук (GoToLastSeen).
    /// В обоих после погони: увидел игрока, и тот смотрит на букет, - подходит и осматривает его (HoleFaceChaseTruce).
    /// </summary>
    public class HoleFaceSearchState : NpcSearchState
    {
        private readonly INpcPlayerCheck m_Check;
        private readonly INpcHearing m_Hearing;
        private readonly HoleFaceChaseTruce m_Truce;
        private readonly float m_CalmSearchSeconds;
        private readonly float m_LoseAfterSeconds;

        public HoleFaceSearchState(INpcPlayerCheck check, INpcHearing hearing, HoleFaceChaseTruce truce, float calmSearchSeconds,
            float loseAfterSeconds)
        {
            m_Truce = truce;
            m_Check = check;
            m_Hearing = hearing;
            m_CalmSearchSeconds = calmSearchSeconds;
            m_LoseAfterSeconds = loseAfterSeconds;
        }

        public override NpcStateId? Tick(NpcBlackboard blackboard, float deltaTime)
        {
            if (m_Truce.Tick(blackboard.CanSeePlayer, deltaTime))
            {
                return HoleFaceChaseTruce.Accept(blackboard);
            }

            if (blackboard.IsAggressive && blackboard.TimeSincePlayerLastSeen >= m_LoseAfterSeconds)
            {
                blackboard.Controller.SetAggressive(false);
                blackboard.Controller.LogDebug($"не видел игрока {m_LoseAfterSeconds:0.#} с - потерял");
                return NpcStateId.GoToLastSeen;
            }

            var next = base.Tick(blackboard, deltaTime);
            return next == NpcStateId.Chase && m_Truce.CanAcceptFound() ? HoleFaceChaseTruce.Accept(blackboard) : next;
        }

        protected override NpcStateId? ReactToPlayer(NpcBlackboard blackboard)
        {
            if (blackboard.IsAggressive)
            {
                return base.ReactToPlayer(blackboard);
            }

            return NpcPlayerCheckReaction.OnPlayerSeen(blackboard, m_Check)
                   ?? NpcPlayerCheckReaction.OnPlayerHeard(blackboard, m_Hearing);
        }

        // Спокойный поиск - тоже поиск (стандартный ищет, только пока бот агрессивен).
        protected override bool KeepsSearching(NpcBlackboard blackboard)
        {
            return true;
        }

        // После погони ищет, пока не потеряет игрока (LoseAfterSeconds), а не по времени.
        protected override float LocalSearchDuration(NpcBlackboard blackboard)
        {
            return blackboard.IsAggressive ? float.MaxValue : m_CalmSearchSeconds;
        }
    }
}
