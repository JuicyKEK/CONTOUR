using Game.Scripts.NPC.Runtime.Core;
using Game.Scripts.NPC.Runtime.States;
using UnityEngine;
using UnityEngine.AI;

namespace Game.Scripts.NPC.Behaviours.Fearful
{
    /// <summary>
    /// Бегство через проходы, не вплотную к стенам (BodyPathRunner). Перед сдачей несколько раз проверяем выходы из помещения.
    /// Сдаётся только там, где выход перегорожен креслом-каталкой (FearfulContext.IsRoomClosed), иначе проскакивает мимо игрока.
    /// </summary>
    public class FearfulFleeState : NpcPanicState
    {
        private const float RecalcInterval = 0.5f;
        private const float BlockedInterval = 0.2f;
        // Проскакивая ближе этого (м) к игроку, путь проверяем каждый кадр: он может шагнуть навстречу.
        private const float SlipCheckDistance = 1.5f;
        private readonly FearfulContext m_Context;
        private EscapeRoute m_Route;
        private float m_RecalcTimer;
        private bool m_Moving;
        private float m_BlockedSeconds;
        private bool m_Waiting;
        private bool m_TryFirstPassage;
        private bool m_FirstRun;
        private int m_ClosedMask;

        public FearfulFleeState(FearfulContext context)
        {
            m_Context = context;
        }

        public override void Enter(NpcBlackboard blackboard)
        {
            base.Enter(blackboard);
            m_FirstRun = !m_Context.HasFled;
            m_TryFirstPassage = m_FirstRun;
            m_Context.HasFled = true;
            m_Context.Hesitation = 0f;
            m_Waiting = false;
            m_Context.CurrentCorner = null;
            m_RecalcTimer = 0f;
            m_BlockedSeconds = 0f;
            m_Moving = false;
            m_Route = default;
            m_ClosedMask = m_Context.Passages.ClosedMask;
            m_Context.Runner.LeavePose(blackboard, FleeQuery(blackboard));
            NpcNavigation.SetSpeed(blackboard.Agent, m_Context.Settings.FleeSpeed);
        }

        public override void Exit(NpcBlackboard blackboard)
        {
            m_Context.Runner.Release(blackboard.Agent);
            m_Context.Hesitation = 0f;
        }

        public override NpcStateId? Tick(NpcBlackboard blackboard, float deltaTime)
        {
            if (m_Context.IsTorn)
            {
                return null;
            }

            m_Context.Hesitation = 0f;
            var agent = blackboard.Agent;
            if (!NpcNavigation.IsReady(agent) || agent.pathPending || blackboard.PlayerTransform == null)
            {
                m_BlockedSeconds = 0f;
                return null;
            }

            if (m_Waiting && !CanConfirmBlock(blackboard))
            {
                m_BlockedSeconds = 0f;
                return m_Context.TryPickRelocation(blackboard) ? NpcStateId.Sneak : null;
            }

            if (m_Moving)
            {
                if (FearfulMoves.HandleDoorAhead(blackboard, true) ||
                    (agent.hasPath && agent.pathStatus != NavMeshPathStatus.PathComplete))
                {
                    m_Moving = false;
                }
                else if (FearfulMoves.HasArrived(blackboard))
                {
                    bool arrived = (agent.nextPosition - m_Route.Next).sqrMagnitude <= 0.25f;
                    m_Moving = false;
                    if (arrived && m_Route.Via.HasValue)
                    {
                        m_Route.Via = null;
                        var query = FleeQuery(blackboard);
                        if (CornerPaths.TryGetSafePath(query, m_Route.Target, out _) && CanContinueRoute(query) &&
                            StartLeg(blackboard))
                        {
                            return null;
                        }
                    }
                    else if (arrived && m_Route.Corner != null && !m_Context.Senses.IsChased &&
                             CanContinueRoute(FleeQuery(blackboard)))
                    {
                        m_Context.CurrentCorner = m_Route.Corner;
                        return NpcStateId.Peek;
                    }
                }

                // За полсекунды на полном ходу можно проскочить игрока. При сближении
                // проверяем проход чаще, не пересчитывая все варианты каждый кадр.
                if (!m_Moving)
                {
                    m_RecalcTimer = 0f;
                }
                else if (m_Context.Senses.PlayerDistance < 4f)
                {
                    bool isPassing = m_Route.SlipRadius > 0f && m_Context.Senses.PlayerDistance < SlipCheckDistance;
                    m_RecalcTimer = Mathf.Min(m_RecalcTimer, isPassing ? 0f : 0.1f);
                }
            }

            // Кресло встало в проём или уехало из него - путь проверяем сразу.
            if (m_ClosedMask != m_Context.Passages.ClosedMask)
            {
                m_ClosedMask = m_Context.Passages.ClosedMask;
                m_RecalcTimer = 0f;
            }

            m_RecalcTimer -= deltaTime;
            if (m_RecalcTimer <= 0f)
            {
                RecalculateFleeDestination(blackboard);
            }

            if (m_Moving)
            {
                m_Context.Runner.Tick(blackboard, deltaTime);
                m_BlockedSeconds = 0f;
                return null;
            }

            if (!CanConfirmBlock(blackboard))
            {
                m_BlockedSeconds = 0f;
                m_Waiting = true;
                m_RecalcTimer = 0f;
                return m_Context.TryPickRelocation(blackboard) ? NpcStateId.Sneak : null;
            }

            // Неудачный пересчёт ещё не означает, что игрок загнал двойняшек.
            m_BlockedSeconds += deltaTime;
            m_Context.Hesitation = Mathf.Clamp01(m_BlockedSeconds / m_Context.Settings.ConfirmSeconds);
            if (FearfulMoves.FacePlayer(blackboard, deltaTime))
            {
                // Небольшой шаг назад, только если за спиной свободно.
                Vector3 back = -blackboard.Self.forward;
                if (!agent.Raycast(agent.nextPosition + back * 0.25f, out _) &&
                    !Physics.Raycast(agent.nextPosition + Vector3.up, back, agent.radius + 0.25f,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                {
                    agent.Move(back * (0.32f * deltaTime));
                }
            }
            if (m_BlockedSeconds >= m_Context.Settings.ConfirmSeconds)
            {
                RecalculateFleeDestination(blackboard);
                if (!m_Moving && m_BlockedSeconds > 0f)
                {
                    if (m_Context.IsRoomClosed(blackboard))
                    {
                        return NpcStateId.Cower;
                    }

                    Slip(blackboard);
                }
            }

            return null;
        }

        // Выходы свободны - сдаваться рано. Просвета мимо игрока нет - ждёт, пока он отойдёт.
        private void Slip(NpcBlackboard blackboard)
        {
            m_BlockedSeconds = 0f;
            if (m_Context.Escape.TrySlip(m_Context.CreateQuery(blackboard), out m_Route))
            {
                StartLeg(blackboard);
            }
        }

        protected override void RecalculateFleeDestination(NpcBlackboard blackboard)
        {
            m_Waiting = false;
            var query = FleeQuery(blackboard);
            m_RecalcTimer = RecalcInterval;
            // Не менять выбранный проём на полпути из-за того, что он временно ближе к игроку.
            if (m_Moving && CanContinueLeg(query) &&
                CanContinueRoute(query) &&
                (!m_Route.Via.HasValue ||
                 CornerPaths.TryLeg(query, m_Route.Next, m_Route.Target, false, out _, out _)))
            {
                return;
            }

            m_Moving = false;
            m_Route = default;
            query = FleeQuery(blackboard);
            if (m_TryFirstPassage)
            {
                m_TryFirstPassage = false;
                if (TryFirstPassage(query) && StartLeg(blackboard))
                {
                    return;
                }
            }

            if (m_Context.Escape.TryFind(query, out m_Route))
            {
                m_BlockedSeconds = 0f;
                if (StartLeg(blackboard))
                {
                    return;
                }
            }

            m_RecalcTimer = BlockedInterval;
            m_Context.Runner.Release(blackboard.Agent);
            NpcNavigation.Halt(blackboard.Agent);
        }

        private bool CanConfirmBlock(NpcBlackboard blackboard)
        {
            // Игрок может держать проход, скрывшись за косяком. В открытом коридоре
            // по-прежнему требуем прямого контакта, чтобы не сдаваться за стеной.
            var senses = m_Context.Senses;
            return senses.CanSeePlayer || (senses.PlayerDistance <= m_Context.Settings.NoticeDistance &&
                m_Context.CreateQuery(blackboard).CurrentArea != null);
        }

        private CornerQuery FleeQuery(NpcBlackboard blackboard)
        {
            var query = m_Context.CreateQuery(blackboard);
            query.FirstRun = m_FirstRun;
            if (m_Route.SlipRadius > 0f && !m_Context.Passages.HasClosed(query.CurrentArea))
            {
                query.FirstRun = false;
                query.HoldRadius = m_Route.SlipRadius;
            }

            return query;
        }

        // Проверяем остаток пути, по которому бежит. Он закрыт - к той же цели может вести другой: у самой стены или мимо кресла.
        private bool CanContinueLeg(CornerQuery query)
        {
            var runner = m_Context.Runner;
            return (runner.TryGetRest(query, out var rest) && CornerPaths.IsSafe(query, rest, true, out _, out _)) ||
                   (CornerPaths.TryGetSafePath(query, m_Route.Next, out _) && runner.TryStart(query, m_Route.Next));
        }

        private bool CanContinueRoute(CornerQuery query)
        {
            // Если цель в той же комнате, отдельно проверяем, остался ли выход.
            var area = query.CurrentArea;
            return area == null ||
                   !area.LocalBounds.Contains(query.Settings.RouteSpace.InverseTransformPoint(m_Route.Target)) ||
                   m_Context.Escape.CanLeave(query, area);
        }

        // Если игрок перекрыл первый обход, ищем другой путь с теми же ограничениями.
        private bool TryFirstPassage(CornerQuery query)
        {
            var local = query.Settings.FirstVia;
            var space = query.Settings.RouteSpace;
            var corner = query.Settings.FirstHideout;
            if (space == null || corner == null ||
                !NavMesh.SamplePosition(space.TransformPoint(local.x, 0f, local.y), out var via, 0.45f, query.Filter) ||
                !CornerPaths.TryGetApproach(query.Agent, corner, out var end) ||
                !CornerPaths.TryGetSafePath(query, via.position, out _) ||
                !CornerPaths.TryLeg(query, via.position, end, false, out _, out _))
            {
                return false;
            }

            m_Route = new EscapeRoute { Via = via.position, Target = end, Corner = corner };
            return true;
        }

        private bool StartLeg(NpcBlackboard blackboard)
        {
            m_Moving = m_Context.Runner.TryStart(FleeQuery(blackboard), m_Route.Next);
            if (m_Moving)
            {
                NpcNavigation.SetStopped(blackboard.Agent, false);
                m_Context.Hesitation = 0f;
                m_RecalcTimer = RecalcInterval;
                blackboard.Controller.LogDebug(m_Route.Via.HasValue ? "обходит игрока через проход" : "убегает");
            }

            return m_Moving;
        }
    }
}
