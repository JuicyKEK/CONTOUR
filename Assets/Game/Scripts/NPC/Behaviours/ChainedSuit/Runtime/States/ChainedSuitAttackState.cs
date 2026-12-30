using Game.Scripts.NPC.Runtime.Core;
using Game.Scripts.NPC.Runtime.States;
using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.ChainedSuit
{
    /// <summary>
    /// Атака ChainedSuit. Рядом - штатное убийство (Kill_ChainedSuit). На привязи, игрок дальше Catch Distance - удар цепью
    /// свободной рукой (Swing Key): на Swing Hit Time игрок всё ещё в досягаемости, виден и на той же высоте - убийство, иначе
    /// промах и Swing Cooldown секунд без ударов.
    /// </summary>
    public sealed class ChainedSuitAttackState : NpcAttackState
    {
        // Как в NpcAttackState: дальше Catch Distance плюс столько - уже не рядом.
        private const float ReachTolerance = 0.6f;
        private const float FaceDegreesPerSecond = 360f;

        private readonly ChainedSuitMind m_Mind;
        private bool m_IsSwing;
        private bool m_IsResolved;
        private float m_Time;

        public ChainedSuitAttackState(ChainedSuitMind mind)
        {
            m_Mind = mind;
        }

        public override void Enter(NpcBlackboard blackboard)
        {
            m_IsSwing = m_Mind.Bonds.IsLeashed && blackboard.DistanceToPlayer > blackboard.Definition.CatchDistance + ReachTolerance;

            if (!m_IsSwing)
            {
                base.Enter(blackboard);
                return;
            }

            m_Time = 0f;
            m_IsResolved = false;
            NpcNavigation.Halt(blackboard.Agent);
            m_Mind.Body.Play(m_Mind.Settings.SwingKey);
            blackboard.Controller.LogDebug("бьёт цепью");
        }

        public override NpcStateId? Tick(NpcBlackboard blackboard, float deltaTime)
        {
            if (!m_IsSwing)
            {
                return base.Tick(blackboard, deltaTime);
            }

            m_Time += deltaTime;
            var player = blackboard.PlayerTransform;

            if (player != null && !m_IsResolved)
            {
                NpcNavigation.FaceTowards(blackboard.Self, player.position, FaceDegreesPerSecond, deltaTime);
            }

            if (!m_IsResolved && m_Time >= m_Mind.Settings.SwingHitTime)
            {
                m_IsResolved = true;

                if (m_Mind.Sees(blackboard) && !blackboard.Controller.IsPlayerCaptured && m_Mind.IsPlayerAtKillHeight(blackboard)
                    && m_Mind.FlatDistanceToPlayer(blackboard) <= m_Mind.Settings.SwingReach)
                {
                    blackboard.Controller.LogDebug("цепь достала игрока");
                    blackboard.Controller.ApplyAttack();
                    return null;
                }

                blackboard.Controller.LogDebug("цепь не достала");
            }

            if (m_Time < m_Mind.Settings.SwingDuration)
            {
                return null;
            }

            m_Mind.SwingReadyTime = Time.time + m_Mind.Settings.SwingCooldown;
            return NpcStateId.Chase;
        }

        public override void Exit(NpcBlackboard blackboard)
        {
            if (!m_IsSwing)
            {
                base.Exit(blackboard);
                return;
            }

            NpcNavigation.SetStopped(blackboard.Agent, false);
        }
    }
}
