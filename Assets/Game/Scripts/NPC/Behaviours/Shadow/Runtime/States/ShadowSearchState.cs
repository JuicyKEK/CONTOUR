using Game.Scripts.Hiding.Runtime.Interfaces;
using Game.Scripts.NPC.Runtime.Core;
using Game.Scripts.NPC.Runtime.States;

namespace Game.Scripts.NPC.Behaviours.Shadow
{
    /// <summary>
    /// Поиск ElevatorShadow там, где потерял игрока: сначала осматривает шкафы рядом (ShadowLockerPlan - видел, как игрок
    /// залез, - именно этот; иначе соседние в одном-двух ближайших рядах, шкаф с игроком - с шансом из настроек), потом
    /// штатный поиск по точкам вокруг (Local Search Duration типа бота) и возврат к брожению. Видит - погоня, слышит - на звук;
    /// дверцу шкафа с игроком уже открыл - не отвлекается.
    /// </summary>
    public class ShadowSearchState : NpcSearchState
    {
        private readonly ShadowSenses m_Senses;
        private readonly ShadowLockerPlan m_Plan;
        private readonly ShadowLockerInspection m_Inspection;
        private readonly IPlayerHidingControl m_Hiding;
        private bool m_IsInspecting;

        public ShadowSearchState(ShadowSenses senses, ShadowLockerPlan plan, ShadowLockerInspection inspection, IPlayerHidingControl hiding)
        {
            m_Senses = senses;
            m_Plan = plan;
            m_Inspection = inspection;
            m_Hiding = hiding;
        }

        public override void Enter(NpcBlackboard blackboard)
        {
            base.Enter(blackboard);
            var playerLocker = m_Hiding != null && m_Hiding.Locker != null && m_Hiding.Locker.IsPlayerInside ? m_Hiding.Locker : null;
            m_Plan.Build(blackboard.SearchCenter, m_Senses.SeenLocker, playerLocker);
            m_Senses.ForgetLocker();
            m_IsInspecting = false;

            if (m_Plan.Count > 0)
            {
                blackboard.Controller.LogDebug($"осмотрит шкафов: {m_Plan.Count}" +
                                               (m_Plan.PlayerLockerPlanned > 0 ? " (среди них шкаф с игроком)" : ""));
                NextLocker(blackboard);
            }
        }

        public override NpcStateId? Tick(NpcBlackboard blackboard, float deltaTime)
        {
            m_Senses.Begin(blackboard);
            var next = TickSensing(blackboard, deltaTime);
            m_Senses.End(blackboard);
            return next;
        }

        public override void Exit(NpcBlackboard blackboard)
        {
            if (m_IsInspecting)
            {
                m_Inspection.Stop(blackboard);
                m_IsInspecting = false;
            }

            m_Plan.Clear();
            base.Exit(blackboard);
        }

        protected override NpcStateId? ReactToPlayer(NpcBlackboard blackboard)
        {
            return m_Senses.React(blackboard);
        }

        protected override bool KeepsSearching(NpcBlackboard blackboard)
        {
            return true;
        }

        private NpcStateId? TickSensing(NpcBlackboard blackboard, float deltaTime)
        {
            if (!m_IsInspecting)
            {
                return base.Tick(blackboard, deltaTime);
            }

            if (!m_Inspection.IsCommitted)
            {
                var reaction = m_Senses.React(blackboard);

                if (reaction.HasValue)
                {
                    return reaction;
                }

                if (ShadowDoors.HandleAhead(blackboard))
                {
                    return null;
                }
            }

            var result = m_Inspection.Tick(blackboard, deltaTime);

            switch (result)
            {
                case ShadowLockerInspection.Result.Running:
                    return null;
                case ShadowLockerInspection.Result.Killed:
                    // Убийство переключило бота само (NpcController.ApplyAttack).
                    m_IsInspecting = false;
                    m_Plan.Clear();
                    return null;
                default:
                    NextLocker(blackboard);
                    return null;
            }
        }

        private void NextLocker(NpcBlackboard blackboard)
        {
            if (m_Plan.TryNext(out var locker))
            {
                m_IsInspecting = true;
                m_Inspection.Begin(blackboard, locker);
                return;
            }

            // Шкафы кончились - штатный поиск вокруг с начала.
            m_IsInspecting = false;
            base.Enter(blackboard);
        }
    }
}
