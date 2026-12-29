using Game.Scripts.NPC.Runtime.Core;
using Game.Scripts.NPC.Runtime.States;
using UnityEngine.AI;

namespace Game.Scripts.NPC.Behaviours.Shadow
{
    /// <summary>
    /// Идёт туда, где последний раз видел или слышал игрока: на звук - шагом поиска, за потерянным из виду - бегом погони.
    /// По пути услышал снова - сворачивает туда. Дошёл, никого - осматривается на месте и ищет (Search: шкафы рядом).
    /// </summary>
    public class ShadowGoToLastSeenState : NpcMoveToState
    {
        private const float TargetSampleDistance = 2f;

        private readonly ShadowSenses m_Senses;
        private readonly ShadowSettingsSO m_Settings;

        public ShadowGoToLastSeenState(ShadowSenses senses, ShadowSettingsSO settings)
        {
            m_Senses = senses;
            m_Settings = settings;
        }

        public override NpcStateId Id => NpcStateId.GoToLastSeen;

        public override void Enter(NpcBlackboard blackboard)
        {
            SetTarget(blackboard);
            base.Enter(blackboard);
        }

        public override NpcStateId? Tick(NpcBlackboard blackboard, float deltaTime)
        {
            m_Senses.Begin(blackboard);
            var next = TickSensing(blackboard, deltaTime);
            m_Senses.End(blackboard);
            return next;
        }

        private NpcStateId? TickSensing(NpcBlackboard blackboard, float deltaTime)
        {
            if (blackboard.CanSeePlayer)
            {
                return NpcStateId.Chase;
            }

            if (m_Senses.TryHear(blackboard))
            {
                SetTarget(blackboard);
                NpcNavigation.SetSpeed(blackboard.Agent, blackboard.GetSpeed(blackboard.MovePace));
                NpcNavigation.TrySetDestination(blackboard.Agent, blackboard.MoveTarget);
                blackboard.Controller.LogDebug("услышал снова - сворачивает на звук");
                return null;
            }

            var next = base.Tick(blackboard, deltaTime);

            if (next != NpcStateId.Idle)
            {
                return next;
            }

            blackboard.Controller.LookAround(m_Settings.LookAroundSeconds, m_Settings.LookAroundAngle, m_Settings.LookAroundPeriod,
                m_Settings.LookAroundKey, NpcStateId.Search);
            return null;
        }

        private void SetTarget(NpcBlackboard blackboard)
        {
            var target = blackboard.HasLastKnownPlayerPosition ? blackboard.LastKnownPlayerPosition : blackboard.Self.position;
            var agent = blackboard.Agent;

            if (agent != null && NavMesh.SamplePosition(target, out var hit, TargetSampleDistance, agent.areaMask))
            {
                target = hit.position;
            }

            blackboard.MoveTarget = target;
            blackboard.MoveTargetRotation = null;
            blackboard.MovePace = m_Senses.IsLastHeard ? NpcPace.Search : NpcPace.Chase;
            blackboard.MoveTargetKey = null;
            blackboard.IsMoveExact = false;
            blackboard.SearchCenter = target;
        }
    }
}
