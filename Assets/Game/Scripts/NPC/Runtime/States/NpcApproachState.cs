using System;
using Game.Scripts.NPC.Runtime.Core;
using Game.Scripts.NPC.Runtime.Interfaces;

namespace Game.Scripts.NPC.Runtime.States
{
    /// <summary>
    /// Напряжённо идёт к игроку со скоростью Speed; анимация ходьбы (ключ действия - например 'Approach') играет, пока он в
    /// этом состоянии. Когда время от начала подхода (NpcCheckWindow) вышло, игрок должен проходить проверку (INpcPlayerCheck -
    /// HoleFace: смотреть на букет): проходит - бот подходит к нему на InspectDistance и осматривает (Inspect); не проходит -
    /// погоня (Chase). После этого момента игрок, переставший проходить проверку, - тоже погоня. Игрок пропал из виду - бот
    /// идёт туда, где видел его последним, и ждёт там; отсчёт идёт дальше, но решить бот может, только когда снова увидит
    /// игрока. Не видел его дольше, чем помнит, - ищет его там (GoToLastSeen).
    /// </summary>
    public class NpcApproachState : NpcState
    {
        private const float FaceDegreesPerSecond = 240f;
        private const float RepathInterval = 0.25f;

        private readonly INpcPlayerCheck m_Check;
        private readonly NpcCheckWindow m_Window;
        private readonly float m_InspectDistance;
        private readonly Func<float> m_Speed;
        private readonly string m_ActionKey;
        private float m_RepathTimer;
        private bool m_IsGoingToLastSeen;

        /// <param name="speed">С какой скоростью идёт, м/с: спрашивается в начале каждого подхода.</param>
        public NpcApproachState(INpcPlayerCheck check, NpcCheckWindow window, float inspectDistance, Func<float> speed,
            string actionKey)
        {
            m_Check = check;
            m_Window = window;
            m_InspectDistance = inspectDistance;
            m_Speed = speed;
            m_ActionKey = actionKey;
        }

        public override NpcStateId Id => NpcStateId.Approach;

        public override void Enter(NpcBlackboard blackboard)
        {
            m_Window.Restart();
            m_RepathTimer = 0f;
            m_IsGoingToLastSeen = false;
            NpcNavigation.SetSpeed(blackboard.Agent, m_Speed());
            NpcNavigation.SetStopped(blackboard.Agent, false);
            blackboard.Controller.PlayMovingAnimationSound(m_ActionKey);
        }

        public override NpcStateId? Tick(NpcBlackboard blackboard, float deltaTime)
        {
            if (m_Window.HasForgottenPlayer(blackboard))
            {
                return NpcStateId.GoToLastSeen;
            }

            m_Window.Tick(deltaTime);

            // Проверить игрока бот может, только пока видит его: не видит - ни погони, ни осмотра.
            if (!blackboard.CanSeePlayer)
            {
                GoToLastSeenPlace(blackboard);
                return null;
            }

            m_IsGoingToLastSeen = false;
            bool isWindowOver = m_Window.IsOver;

            if (isWindowOver && !m_Check.IsMet)
            {
                return NpcPlayerCheckReaction.StartChase(blackboard);
            }

            if (blackboard.DistanceToPlayer <= m_InspectDistance)
            {
                NpcNavigation.Halt(blackboard.Agent);
                NpcNavigation.FaceTowards(blackboard.Self, blackboard.PlayerTransform.position, FaceDegreesPerSecond, deltaTime);
                return isWindowOver ? NpcStateId.Inspect : null;
            }

            m_RepathTimer -= deltaTime;

            if (m_RepathTimer <= 0f)
            {
                m_RepathTimer = RepathInterval;
                NpcNavigation.SetStopped(blackboard.Agent, false);
                NpcNavigation.TrySetDestination(blackboard.Agent, blackboard.PlayerTransform.position);
            }

            return null;
        }

        public override void Exit(NpcBlackboard blackboard)
        {
            NpcNavigation.SetStopped(blackboard.Agent, false);
            blackboard.Controller.EndMovingAnimation();
        }

        // Место не меняется, пока игрока не видно, поэтому путь строится один раз; дошёл - стоит там.
        private void GoToLastSeenPlace(NpcBlackboard blackboard)
        {
            if (!m_IsGoingToLastSeen)
            {
                m_IsGoingToLastSeen = true;
                m_RepathTimer = 0f;
                NpcNavigation.SetStopped(blackboard.Agent, false);
                NpcNavigation.TrySetDestination(blackboard.Agent, blackboard.LastKnownPlayerPosition);
                return;
            }

            if (NpcNavigation.HasArrived(blackboard.Agent))
            {
                NpcNavigation.Halt(blackboard.Agent);
            }
        }
    }
}
