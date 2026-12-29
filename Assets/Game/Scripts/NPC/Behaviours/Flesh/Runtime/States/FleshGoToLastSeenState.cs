using Game.Scripts.NPC.Runtime.Core;
using Game.Scripts.NPC.Runtime.Interfaces;
using Game.Scripts.NPC.Runtime.States;

namespace Game.Scripts.NPC.Behaviours.Flesh
{
    /// <summary>
    /// Flesh_3 бежит туда, где видел (или слышал) игрока последним (подменяет GoToLastSeen) - штатно: дошёл и не видит -
    /// осматривается, потом поиск вокруг этого места. Бежит тяжело (FleshHeavyTurns), к ближайшему месту на своём NavMesh.
    /// Увидел игрока в морозильнике - погоня; увидел его за границей (на кухне) - отпускает и снова бродит
    /// (FleshBorderCheck). На новые звуки по пути не отвлекается.
    /// Пришёл из погони (потерял игрока, игрок ушёл из морозильника) - рёв погони заново не играет; услышал игрока в обходе
    /// или поиске - ревёт, как в погоне.
    /// </summary>
    public class FleshGoToLastSeenState : NpcGoToLastSeenState
    {
        private readonly FleshSenses m_Senses;
        private readonly FleshArena m_Arena;
        private readonly FleshHeavyTurns m_Turns;
        private readonly FleshChaseState m_Chase;

        public FleshGoToLastSeenState(FleshSenses senses, FleshArena arena, FleshHeavyTurns turns, INpcPlayerCheck border,
            FleshHuntSettingsSO settings, FleshChaseState chase)
            : base(border, NpcPace.Chase, settings.LookAroundSeconds, settings.LookAroundAngle, settings.LookAroundPeriod,
                settings.LookAroundKey, NpcStateId.Search)
        {
            m_Senses = senses;
            m_Arena = arena;
            m_Turns = turns;
            m_Chase = chase;
        }

        public override void Enter(NpcBlackboard blackboard)
        {
            if (blackboard.HasLastKnownPlayerPosition
                && m_Arena.TryGetNearestPlace(blackboard.LastKnownPlayerPosition, out var place))
            {
                blackboard.LastKnownPlayerPosition = place;
            }

            m_Turns.Begin(blackboard.Agent);
            base.Enter(blackboard);
            m_Turns.Tick(blackboard.Agent);
        }

        protected override string GetStartSoundKey(NpcBlackboard blackboard)
        {
            return m_Chase != null && m_Chase.IsJustExited ? null : base.GetStartSoundKey(blackboard);
        }

        public override NpcStateId? Tick(NpcBlackboard blackboard, float deltaTime)
        {
            m_Senses.BeginLook(blackboard);
            var next = TickLooking(blackboard, deltaTime);
            m_Senses.EndLook(blackboard);
            return next;
        }

        private NpcStateId? TickLooking(NpcBlackboard blackboard, float deltaTime)
        {
            if (m_Senses.CanSeeHuntable(blackboard))
            {
                return NpcStateId.Chase;
            }

            var next = base.Tick(blackboard, deltaTime);
            m_Turns.Tick(blackboard.Agent);
            return next;
        }

        public override void Exit(NpcBlackboard blackboard)
        {
            base.Exit(blackboard);
            m_Turns.End(blackboard.Agent);
        }
    }
}
