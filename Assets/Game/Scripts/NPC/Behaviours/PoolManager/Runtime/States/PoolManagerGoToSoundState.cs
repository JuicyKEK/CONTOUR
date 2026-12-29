using System.Collections.Generic;
using Game.Scripts.NPC.Runtime.Core;
using Game.Scripts.NPC.Runtime.States;
using UnityEngine;
using UnityEngine.AI;

namespace Game.Scripts.NPC.Behaviours.PoolManager
{
    /// <summary>
    /// На суше: идёт туда, где последний раз слышал игрока (темп погони). Услышал снова - сворачивает на звук, увидел вплотную -
    /// погоня. Дошёл, никого - шарит рукой по полу (Grope): игрок в полосе руки, пока рука на полу (Grope Catch From - To), -
    /// пойман; надо успеть отойти вприсядку. Дошарил - спокойное состояние (радио или точки суши).
    /// Заперт в сауне - сразу в спокойное (там он бьёт в дверь).
    /// </summary>
    public sealed class PoolManagerGoToSoundState : NpcMoveToState
    {
        private const float TargetSampleDistance = 2f;
        private const float GropeHeightTolerance = 1f;

        private readonly PoolManagerMind m_Mind;
        private readonly List<Vector3> m_Way = new();
        private bool m_IsGroping;
        private float m_GropeTime;

        public PoolManagerGoToSoundState(PoolManagerMind mind)
        {
            m_Mind = mind;
        }

        public override NpcStateId Id => NpcStateId.GoToLastSeen;

        public override void Enter(NpcBlackboard blackboard)
        {
            m_IsGroping = false;
            SetTarget(blackboard);
            base.Enter(blackboard);
        }

        public override NpcStateId? Tick(NpcBlackboard blackboard, float deltaTime)
        {
            m_Mind.Senses.Begin(blackboard);
            var next = TickSensing(blackboard, deltaTime);
            m_Mind.Senses.End(blackboard);
            return next;
        }

        public override void Exit(NpcBlackboard blackboard)
        {
            base.Exit(blackboard);

            if (m_IsGroping)
            {
                m_IsGroping = false;
                m_Mind.Body.Locomotion();
            }
        }

        protected override string GetStartSoundKey(NpcBlackboard blackboard) => null;

        private NpcStateId? TickSensing(NpcBlackboard blackboard, float deltaTime)
        {
            if (m_Mind.Phase != PoolManagerPhase.Land || m_Mind.IsTrapped)
            {
                return NpcStateId.Patrol;
            }

            var senses = m_Mind.Senses;
            var player = blackboard.PlayerTransform;

            if (senses.SeesNear(player))
            {
                PoolManagerSenses.Remember(blackboard, player.position);
                return NpcStateId.Chase;
            }

            if (senses.TryHearPlayer(blackboard))
            {
                m_Mind.MarkHeard();
                StopGrope();
                base.Exit(blackboard);
                SetTarget(blackboard);
                base.Enter(blackboard);
                blackboard.Controller.LogDebug("услышал снова - на звук");
                return null;
            }

            if (m_IsGroping)
            {
                return TickGrope(blackboard, player, deltaTime);
            }

            if (base.Tick(blackboard, deltaTime) == NpcStateId.Idle)
            {
                // Дверь сауны позади - к следующей точке; дошёл до звука - шарит рукой.
                if (m_Way.Count > 1)
                {
                    base.Exit(blackboard);
                    m_Way.RemoveAt(0);
                    SetWayPoint(blackboard);
                    base.Enter(blackboard);
                    return null;
                }

                StartGrope(blackboard);
            }

            return null;
        }

        private void StartGrope(NpcBlackboard blackboard)
        {
            NpcNavigation.Halt(blackboard.Agent);
            m_IsGroping = true;
            m_GropeTime = 0f;
            m_Mind.Body.Play(PoolManagerBody.GropeState, true);
            blackboard.Controller.LogDebug("дошёл до звука, никого - шарит рукой по полу");
        }

        private void StopGrope()
        {
            if (!m_IsGroping)
            {
                return;
            }

            m_IsGroping = false;
            m_Mind.Body.Locomotion();
        }

        private NpcStateId? TickGrope(NpcBlackboard blackboard, Transform player, float deltaTime)
        {
            var settings = m_Mind.Settings;
            m_GropeTime += deltaTime;

            if (m_GropeTime >= settings.GropeCatchFrom && m_GropeTime <= settings.GropeCatchTo && IsInGropeStrip(blackboard.Self, player))
            {
                PoolManagerSenses.Remember(blackboard, player.position);
                blackboard.Controller.LogDebug("нашарил игрока");
                return NpcStateId.Attack;
            }

            if (m_GropeTime < PoolManagerBody.Length(settings.Grope, 6f))
            {
                return null;
            }

            StopGrope();
            blackboard.Controller.PrepareReturnToCalm();
            return NpcStateId.Patrol;
        }

        /// <summary>Игрок в полосе, где шарит рука: перед ним до Grope Reach, вбок до Grope Half Width.</summary>
        public bool IsInGropeStrip(Transform self, Transform player)
        {
            if (player == null || m_Mind.Senses.IsPlayerOut)
            {
                return false;
            }

            var local = Quaternion.Inverse(self.rotation) * (player.position - self.position);
            var settings = m_Mind.Settings;
            return local.z >= 0f && local.z <= settings.GropeReach && Mathf.Abs(local.x) <= settings.GropeHalfWidth
                   && Mathf.Abs(local.y) <= GropeHeightTolerance;
        }

        // Куда идти на звук: место звука не ближе Door Clearance к дверям (там он шарит рукой, стоя в проёме не помещается);
        // через дверь сауны - по оси проёма.
        private void SetTarget(NpcBlackboard blackboard)
        {
            var target = blackboard.HasLastKnownPlayerPosition ? blackboard.LastKnownPlayerPosition : blackboard.Self.position;
            target = m_Mind.AwayFromDoors(target, blackboard.Definition.DoorDetectionMask);
            var agent = blackboard.Agent;

            if (agent != null && agent.isActiveAndEnabled && NavMesh.SamplePosition(target, out var hit, TargetSampleDistance, agent.areaMask))
            {
                target = hit.position;
            }

            m_Way.Clear();
            m_Mind.AddSaunaDoorWay(blackboard.Self.position, target, m_Way);
            m_Way.Add(target);
            blackboard.SearchCenter = target;
            SetWayPoint(blackboard);
        }

        private void SetWayPoint(NpcBlackboard blackboard)
        {
            blackboard.MoveTarget = m_Way[0];
            blackboard.MoveTargetRotation = null;
            blackboard.MovePace = NpcPace.Chase;
            blackboard.MoveTargetKey = null;
            blackboard.IsMoveExact = m_Way.Count > 1;
        }
    }
}
