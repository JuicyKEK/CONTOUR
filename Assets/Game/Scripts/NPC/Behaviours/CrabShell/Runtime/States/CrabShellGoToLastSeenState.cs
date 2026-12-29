using Game.Scripts.NPC.Runtime.Core;
using Game.Scripts.NPC.Runtime.States;
using UnityEngine.AI;

namespace Game.Scripts.NPC.Behaviours.CrabShell
{
    /// <summary>
    /// Бежит туда, где последний раз видел или слышал игрока (бегом погони). По пути увидел - погоня, услышал снова - сворачивает
    /// на звук. Дошёл, никого, или это место вне его места - осматривается и идёт ложиться. Шкафы не осматривает.
    /// </summary>
    public sealed class CrabShellGoToLastSeenState : NpcMoveToState
    {
        private const float TargetSampleDistance = 2f;

        private readonly CrabShellSenses m_Senses;
        private readonly CrabShellSettingsSO m_Settings;
        private bool m_IsOutside;

        public CrabShellGoToLastSeenState(CrabShellSenses senses, CrabShellSettingsSO settings)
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

        // Звук начала - голос погони (Chase), как у штатной погони.
        protected override string GetStartSoundKey(NpcBlackboard blackboard) => null;

        private NpcStateId? TickSensing(NpcBlackboard blackboard, float deltaTime)
        {
            var player = blackboard.PlayerTransform;

            if (blackboard.CanSeePlayer && player != null && m_Senses.IsInside(player.position))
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

            if (m_IsOutside)
            {
                blackboard.Controller.LogDebug("игрок был вне его места - туда не идёт");
                return CrabShellLoss.GiveUp(blackboard, m_Settings);
            }

            var next = base.Tick(blackboard, deltaTime);

            if (next != NpcStateId.Idle)
            {
                return next;
            }

            blackboard.Controller.LogDebug("дошёл, где потерял игрока, - никого");
            return CrabShellLoss.GiveUp(blackboard, m_Settings);
        }

        private void SetTarget(NpcBlackboard blackboard)
        {
            var target = blackboard.HasLastKnownPlayerPosition ? blackboard.LastKnownPlayerPosition : blackboard.Self.position;
            m_IsOutside = !m_Senses.IsInside(target);
            var agent = blackboard.Agent;

            if (agent != null && NavMesh.SamplePosition(target, out var hit, TargetSampleDistance, agent.areaMask))
            {
                target = hit.position;
            }

            blackboard.MoveTarget = target;
            blackboard.MoveTargetRotation = null;
            blackboard.MovePace = NpcPace.Chase;
            blackboard.MoveTargetKey = null;
            blackboard.IsMoveExact = false;
            blackboard.SearchCenter = target;
        }
    }
}
