using Game.Scripts.NPC.Runtime.Core;
using UnityEngine;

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
        private INpcCorner m_Corner;
        private Phase m_Phase;
        private float m_CheckTimer;
        private Vector3 m_Approach;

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
            m_Corner = m_Picker.Pick(m_Context.CreateQuery(blackboard));

            if (m_Corner != null && CornerPaths.TryGetApproach(blackboard.Agent, m_Corner, out m_Approach)
                                 && NpcNavigation.TrySetDestination(blackboard.Agent, m_Approach))
            {
                m_Phase = Phase.Running;
                NpcNavigation.SetSpeed(blackboard.Agent, m_Context.Settings.FleeSpeed);
                NpcNavigation.SetStopped(blackboard.Agent, false);
                return;
            }

            m_Corner = null;
            m_Phase = Phase.Turning;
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
                    if (FearfulMoves.HandleDoorAhead(blackboard, true))
                    {
                        return NpcStateId.Panic;
                    }

                    if (!blackboard.Agent.pathPending && FearfulMoves.HasArrived(blackboard))
                    {
                        if ((blackboard.Agent.nextPosition - m_Approach).sqrMagnitude > 0.25f || CanEscape(blackboard))
                        {
                            return NpcStateId.Panic;
                        }

                        NpcNavigation.Halt(blackboard.Agent);
                        blackboard.Controller.SetPose(m_Corner.Pose);
                        m_Context.CurrentCorner = m_Corner;
                        SitDown(blackboard);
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
            NpcNavigation.SetStopped(blackboard.Agent, false);
        }

        private bool CanEscape(NpcBlackboard blackboard)
        {
            return !m_Context.Senses.CanSeePlayer || m_Context.Escape.TryFind(m_Context.CreateQuery(blackboard), out _);
        }

        private void SitDown(NpcBlackboard blackboard)
        {
            m_Phase = Phase.Seated;
            m_Context.IsSeated = true;
            m_Context.Senses.ResetNotChased();
            blackboard.Controller.PlayAnimationSound(m_Context.Settings.CowerKey);
            blackboard.Controller.LogDebug(m_Corner != null ? "забилась в угол, трясётся" : "села, где стоит, трясётся");
        }
    }
}
