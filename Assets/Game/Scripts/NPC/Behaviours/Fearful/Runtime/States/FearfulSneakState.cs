using Game.Scripts.NPC.Runtime.Core;
using UnityEngine;
using UnityEngine.AI;

namespace Game.Scripts.NPC.Behaviours.Fearful
{
    /// <summary>
    /// Идёт к углу (TargetCorner), чтобы выглядывать из-за него: бежит (Flee Speed), последние Sneak Distance метров
    /// крадётся (Sneak Speed, ключ Sneak). Дошёл - выглядывает (Peek). Игрок заметил его или подошёл вплотную -
    /// бежит (Panic). До угла не дойти (путь пропал, запертая дверь) - тоже Panic: там он решит заново, куда деться. Путь -
    /// не вплотную к стенам (BodyPathRunner).
    /// </summary>
    public class FearfulSneakState : NpcState
    {
        private readonly FearfulContext m_Context;
        private INpcCorner m_Corner;
        private Vector3 m_Approach;
        private bool m_HasDestination;
        private bool m_IsSneaking;

        public FearfulSneakState(FearfulContext context)
        {
            m_Context = context;
        }

        public override NpcStateId Id => NpcStateId.Sneak;

        public override void Enter(NpcBlackboard blackboard)
        {
            m_Corner = m_Context.TargetCorner;
            m_IsSneaking = false;
            m_Context.Runner.LeavePose(blackboard, m_Context.CreateQuery(blackboard));
            m_HasDestination = CornerPaths.TryGetApproach(blackboard.Agent, m_Corner, out m_Approach)
                               && m_Context.Runner.TryStart(m_Context.CreateQuery(blackboard), m_Approach);
            NpcNavigation.SetSpeed(blackboard.Agent, m_Context.Settings.FleeSpeed);
            NpcNavigation.SetStopped(blackboard.Agent, false);
        }

        public override NpcStateId? Tick(NpcBlackboard blackboard, float deltaTime)
        {
            if (m_Context.IsTorn)
            {
                return null;
            }

            if (m_Context.IsScared || !m_HasDestination)
            {
                return NpcStateId.Panic;
            }

            if (FearfulMoves.HandleDoorAhead(blackboard, !m_IsSneaking))
            {
                return NpcStateId.Panic;
            }

            var agent = blackboard.Agent;

            if (agent.pathPending)
            {
                return null;
            }

            if (!NpcNavigation.IsReady(agent) || (agent.hasPath && agent.pathStatus != NavMeshPathStatus.PathComplete))
            {
                return NpcStateId.Panic;
            }

            if (!m_IsSneaking && agent.remainingDistance <= m_Context.Settings.SneakDistance)
            {
                m_IsSneaking = true;
                NpcNavigation.SetSpeed(agent, m_Context.Settings.SneakSpeed);
                blackboard.Controller.PlayAnimationSound(m_Context.Settings.SneakKey);
            }

            if (!FearfulMoves.HasArrived(blackboard))
            {
                m_Context.Runner.Tick(blackboard, deltaTime);
                return null;
            }

            if ((agent.nextPosition - m_Approach).sqrMagnitude > 0.25f)
            {
                return NpcStateId.Panic;
            }

            m_Context.CurrentCorner = m_Corner;
            return NpcStateId.Peek;
        }

        public override void Exit(NpcBlackboard blackboard)
        {
            m_Context.Runner.Release(blackboard.Agent);
            NpcNavigation.SetStopped(blackboard.Agent, false);
        }
    }
}
