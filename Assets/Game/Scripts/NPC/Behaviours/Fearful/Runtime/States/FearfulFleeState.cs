using Game.Scripts.NPC.Runtime.Core;
using Game.Scripts.NPC.Runtime.States;
using UnityEngine;
using UnityEngine.AI;

namespace Game.Scripts.NPC.Behaviours.Fearful
{
    /// <summary>Бегство через проходы. Сдача требует нескольких проверок и непрерывного контакта.</summary>
    public class FearfulFleeState : NpcPanicState
    {
        private const float RecalcInterval = 0.5f;
        private const float BlockedInterval = 0.2f;
        private readonly FearfulContext m_Context;
        private EscapeRoute m_Route;
        private float m_RecalcTimer;
        private bool m_Moving;
        private float m_BlockedSeconds;
        private bool m_Waiting;

        public FearfulFleeState(FearfulContext context)
        {
            m_Context = context;
        }

        public override void Enter(NpcBlackboard blackboard)
        {
            base.Enter(blackboard);
            m_Context.HasFled = true;
            m_Context.Hesitation = 0f;
            m_Waiting = false;
            m_Context.CurrentCorner = null;
            m_RecalcTimer = 0f;
            m_BlockedSeconds = 0f;
            m_Moving = false;
            NpcNavigation.SetSpeed(blackboard.Agent, m_Context.Settings.FleeSpeed);
        }

        public override void Exit(NpcBlackboard blackboard)
        {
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

            if (m_Waiting && !m_Context.Senses.CanSeePlayer)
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
                        if (CornerPaths.TryGetSafePath(m_Context.CreateQuery(blackboard), m_Route.Target, out _) &&
                            StartLeg(blackboard))
                        {
                            return null;
                        }
                    }
                    else if (arrived && m_Route.Corner != null && !m_Context.Senses.IsChased)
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
                    m_RecalcTimer = Mathf.Min(m_RecalcTimer, 0.1f);
                }
            }

            m_RecalcTimer -= deltaTime;
            if (m_RecalcTimer <= 0f)
            {
                RecalculateFleeDestination(blackboard);
            }

            if (m_Moving || !m_Context.Senses.CanSeePlayer)
            {
                m_BlockedSeconds = 0f;
                if (m_Moving)
                {
                    return null;
                }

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
                    return NpcStateId.Cower;
                }
            }

            return null;
        }

        protected override void RecalculateFleeDestination(NpcBlackboard blackboard)
        {
            m_Waiting = false;
            var query = m_Context.CreateQuery(blackboard);
            m_RecalcTimer = RecalcInterval;
            // Не менять выбранный проём на полпути из-за того, что он временно ближе к игроку.
            if (m_Moving && CornerPaths.TryGetSafePath(query, m_Route.Next, out _) &&
                (!m_Route.Via.HasValue ||
                 CornerPaths.TryLeg(query, m_Route.Next, m_Route.Target, false, out _, out _)))
            {
                return;
            }

            m_Moving = false;
            if (m_Context.Escape.TryFind(query, out m_Route))
            {
                m_BlockedSeconds = 0f;
                if (StartLeg(blackboard))
                {
                    return;
                }
            }

            m_RecalcTimer = BlockedInterval;
            NpcNavigation.Halt(blackboard.Agent);
        }

        private bool StartLeg(NpcBlackboard blackboard)
        {
            m_Moving = NpcNavigation.TrySetDestination(blackboard.Agent, m_Route.Next);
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
