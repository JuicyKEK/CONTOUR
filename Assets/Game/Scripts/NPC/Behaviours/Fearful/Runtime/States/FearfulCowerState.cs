using Game.Scripts.NPC.Runtime.Core;
using UnityEngine;
using UnityEngine.AI;

namespace Game.Scripts.NPC.Behaviours.Fearful
{
    /// <summary>Пока двойняшки не сели, освободившийся выход отменяет сдачу.</summary>
    public class FearfulCowerState : NpcState
    {
        private enum Phase
        {
            Running,
            Turning,
            Seated
        }

        private readonly FearfulContext m_Context;
        private readonly NearestCornerPicker m_Picker;
        private EscapeRoute m_Seat;
        private Phase m_Phase;
        private float m_CheckTimer;
        private float m_Stalled;
        private float m_LastDistance;

        public FearfulCowerState(FearfulContext context)
        {
            m_Context = context;
            m_Picker = new NearestCornerPicker(NpcCornerKind.Cower, context.Settings.CowerSearchDistance);
        }

        public override NpcStateId Id => NpcStateId.Cower;

        public override void Enter(NpcBlackboard blackboard)
        {
            m_Context.IsSeated = false;
            m_CheckTimer = 0f;
            var query = m_Context.CreateSeatQuery(blackboard);
            m_Seat = default;
            m_Seat.Corner = m_Picker.Pick(query);
            if (!CornerPaths.TryGetApproach(blackboard.Agent, m_Seat.Corner, out m_Seat.Target))
            {
                m_Context.Escape.TryFindSeatDetour(query, out m_Seat);
            }

            if (m_Seat.Corner != null && StartLeg(blackboard))
            {
                m_Phase = Phase.Running;
                return;
            }

            TurnInPlace(blackboard);
        }

        private bool StartLeg(NpcBlackboard blackboard)
        {
            if (!m_Context.Runner.TryStart(m_Context.CreateSeatQuery(blackboard), m_Seat.Next))
            {
                return false;
            }

            m_Stalled = 0f;
            m_LastDistance = float.PositiveInfinity;
            NpcNavigation.SetSpeed(blackboard.Agent, m_Context.Settings.FleeSpeed);
            NpcNavigation.SetStopped(blackboard.Agent, false);
            return true;
        }

        private void TurnInPlace(NpcBlackboard blackboard)
        {
            m_Seat = default;
            m_Phase = Phase.Turning;
            m_Context.Runner.Release(blackboard.Agent);
            NpcNavigation.Halt(blackboard.Agent);
        }

        public override NpcStateId? Tick(NpcBlackboard blackboard, float deltaTime)
        {
            if (m_Context.IsTorn)
            {
                return null;
            }

            if (m_Phase != Phase.Seated)
            {
                if (!NpcNavigation.IsReady(blackboard.Agent))
                {
                    return null;
                }

                m_CheckTimer -= deltaTime;
                if (m_CheckTimer <= 0f)
                {
                    m_CheckTimer = 0.2f;
                    if (CanEscape(blackboard))
                    {
                        return NpcStateId.Panic;
                    }
                }
            }

            switch (m_Phase)
            {
                case Phase.Running:
                    var agent = blackboard.Agent;
                    if (agent.pathPending)
                    {
                        return null;
                    }

                    // Если перекрыли уже сам угол, садимся на месте. Только свободный
                    // выход из комнаты может вернуть монстра к бегству.
                    if (agent.remainingDistance < m_LastDistance - 0.05f)
                    {
                        m_LastDistance = agent.remainingDistance;
                        m_Stalled = 0f;
                    }
                    else
                    {
                        m_Stalled += deltaTime;
                    }

                    if (m_Stalled >= 1f || !IsSeatPathSafe(blackboard) || FearfulMoves.HandleDoorAhead(blackboard, true) ||
                        (agent.hasPath && agent.pathStatus != NavMeshPathStatus.PathComplete))
                    {
                        TurnInPlace(blackboard);
                    }
                    else if (FearfulMoves.HasArrived(blackboard))
                    {
                        if (CanEscape(blackboard))
                        {
                            return NpcStateId.Panic;
                        }

                        if ((agent.nextPosition - m_Seat.Next).sqrMagnitude > 0.25f)
                        {
                            TurnInPlace(blackboard);
                        }
                        else if (m_Seat.Via.HasValue)
                        {
                            m_Seat.Via = null;
                            if (!CornerPaths.TryGetSafePath(m_Context.CreateSeatQuery(blackboard), m_Seat.Target, out _) ||
                                !StartLeg(blackboard))
                            {
                                TurnInPlace(blackboard);
                            }
                        }
                        else
                        {
                            NpcNavigation.Halt(agent);
                            blackboard.Controller.SetPose(m_Seat.Corner.Pose);
                            m_Context.CurrentCorner = m_Seat.Corner;
                            SitDown(blackboard);
                        }
                    }
                    else
                    {
                        m_Context.Runner.Tick(blackboard, deltaTime);
                    }

                    return null;

                case Phase.Turning:
                    if (FearfulMoves.FacePlayer(blackboard, deltaTime))
                    {
                        if (CanEscape(blackboard))
                        {
                            return NpcStateId.Panic;
                        }

                        SitDown(blackboard);
                    }

                    return null;

                default:
                    return m_Context.TryPickRelocation(blackboard) ? NpcStateId.Sneak : null;
            }
        }

        public override void Exit(NpcBlackboard blackboard)
        {
            m_Context.IsSeated = false;
            m_Context.Runner.Release(blackboard.Agent);
            NpcNavigation.SetStopped(blackboard.Agent, false);
        }

        private bool CanEscape(NpcBlackboard blackboard)
        {
            if (!m_Context.Senses.OnSameFloor || blackboard.PlayerTransform == null)
            {
                return true;
            }

            return m_Context.Escape.CanEscape(m_Context.CreateQuery(blackboard));
        }

        // Игрок встал между монстром и углом - к углу мимо него не бежит, садится здесь.
        private bool IsSeatPathSafe(NpcBlackboard blackboard)
        {
            var query = m_Context.CreateSeatQuery(blackboard);
            return m_Context.Runner.IsRestSafe(query) || CornerPaths.TryGetSafePath(query, m_Seat.Next, out _);
        }

        private void SitDown(NpcBlackboard blackboard)
        {
            m_Phase = Phase.Seated;
            m_Context.IsSeated = true;
            m_Context.Senses.ResetNotChased();
            blackboard.Controller.PlayAnimationSound(m_Context.Settings.CowerKey);
            blackboard.Controller.LogDebug(m_Seat.Corner != null ? "забилась в угол, трясётся" : "села, где стоит, трясётся");
        }
    }
}
