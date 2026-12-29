using Game.Scripts.NPC.Runtime.Core;
using Game.Scripts.NPC.Runtime.States;
using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.Flesh
{
    /// <summary>
    /// Погоня Flesh_3 (подменяет Chase) - штатная погоня (догнал - атака, тип бота - убийство), но:
    ///  - видит, как все состояния Flesh (FleshSenses): присевшего за укрытием не видит;
    ///  - бег тяжёлой туши (FleshHeavyTurns): на прямой быстрее игрока, на поворотах теряет скорость и его заносит;
    ///  - бежит к месту на своём NavMesh, ближайшему к игроку; игрок там, куда туша не встаёт (щель в островке), - к месту,
    ///    откуда до него можно дотянуться, и хватает через низкое укрытие с Reach Over Distance (FleshReach);
    ///  - потерял игрока (добежал туда, где видел его последним, или не видел дольше Lose Sight Give Up Delay) - не сразу
    ///    поиск, а сначала осмотр на этом месте (GoToLastSeen), потом поиск вокруг, потом снова бродит;
    ///  - игрок ушёл из морозильника (дверь на кухню - граница) - погоня кончается: бот бежит к ближайшему к нему месту по
    ///    эту сторону, осматривается и ищет здесь.
    /// </summary>
    public class FleshChaseState : NpcChaseState
    {
        // В погоне агент встаёт точно у цели: место для захвата через укрытие - на пределе Reach Over Distance.
        private const float ChaseStoppingDistance = 0.1f;
        private const float StandStillTolerance = 0.3f;

        private readonly FleshSenses m_Senses;
        private readonly FleshArena m_Arena;
        private readonly FleshHeavyTurns m_Turns;
        private readonly FleshReach m_Reach;
        private float m_SavedStoppingDistance;
        private bool m_IsTooFarReported;
        private int m_ExitFrame = -1;

        /// <summary>
        /// Погоня кончилась в этом кадре: следующее состояние входит сразу за её выходом (GoToLastSeen после погони не ревёт
        /// заново). Сбрасывается само со следующего кадра - от прошлой погони не остаётся.
        /// </summary>
        public bool IsJustExited => m_ExitFrame == Time.frameCount;

        public FleshChaseState(FleshSenses senses, FleshArena arena, FleshHeavyTurns turns, FleshReach reach)
        {
            m_Senses = senses;
            m_Arena = arena;
            m_Turns = turns;
            m_Reach = reach;
        }

        public override void Enter(NpcBlackboard blackboard)
        {
            m_Reach.Reset();
            m_IsTooFarReported = false;

            if (blackboard.Agent != null)
            {
                m_SavedStoppingDistance = blackboard.Agent.stoppingDistance;
                blackboard.Agent.stoppingDistance = ChaseStoppingDistance;
            }

            m_Turns.Begin(blackboard.Agent);
            base.Enter(blackboard);
            m_Turns.Tick(blackboard.Agent);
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
            var player = blackboard.PlayerTransform;

            if (player != null && !m_Arena.Contains(player.position))
            {
                // Видит его за дверью - бежит к двери; не видит - туда, где видел последним.
                var seen = blackboard.CanSeePlayer ? player.position : blackboard.LastKnownPlayerPosition;
                blackboard.LastKnownPlayerPosition = m_Arena.TryGetNearestPlace(seen, out var border)
                    ? border
                    : blackboard.Self.position;
                blackboard.HasLastKnownPlayerPosition = true;
                blackboard.Controller.LogDebug("игрок ушёл из морозильника - погоня кончилась");
                return NpcStateId.GoToLastSeen;
            }

            if (player != null && blackboard.CanSeePlayer && m_Arena.TryGetNearestPlace(player.position, out var place))
            {
                blackboard.LastKnownPlayerPosition = m_Reach.GetChaseTarget(blackboard, place, deltaTime);

                if (m_Reach.CanGrabOver(blackboard))
                {
                    blackboard.Controller.LogDebug($"хватает через низкое укрытие с {blackboard.DistanceToPlayer:0.00} м");
                    m_Reach.BeginGrabOver();
                    return NpcStateId.Attack;
                }

                ReportTooFar(blackboard);
            }

            var next = base.Tick(blackboard, deltaTime);
            m_Turns.Tick(blackboard.Agent);
            return next == NpcStateId.Search ? NpcStateId.GoToLastSeen : next;
        }

        public override void Exit(NpcBlackboard blackboard)
        {
            base.Exit(blackboard);
            m_Turns.End(blackboard.Agent);
            m_ExitFrame = Time.frameCount;

            if (blackboard.Agent != null)
            {
                blackboard.Agent.stoppingDistance = m_SavedStoppingDistance;
            }
        }

        // Для отладки: игрок там, куда туша не встаёт, бот встал как можно ближе, а дотянуться не может.
        private void ReportTooFar(NpcBlackboard blackboard)
        {
            var agent = blackboard.Agent;
            bool isTooFar = m_Reach.IsPlayerOutOfReach && agent != null && agent.velocity.magnitude < StandStillTolerance
                            && blackboard.DistanceToPlayer > m_Reach.ReachOverDistance;

            if (isTooFar && !m_IsTooFarReported)
            {
                blackboard.Controller.LogDebug($"игрок там, куда не встать: ближе {blackboard.DistanceToPlayer:0.00} м не подойти, " +
                                               $"захват через укрытие с {m_Reach.ReachOverDistance:0.00} м - не дотягивается");
            }

            m_IsTooFarReported = isTooFar;
        }
    }
}
