using Game.Scripts.NPC.Runtime.Core;
using Game.Scripts.NPC.Runtime.Interfaces;

namespace Game.Scripts.NPC.Runtime.States
{
    /// <summary>
    /// Напряжённо идёт к игроку (ключ действия - например 'Approach', скорость - Pace). Через Window секунд от начала
    /// игрок должен проходить проверку (INpcPlayerCheck - HoleFace: смотреть на букет): проходит - бот подходит к нему на
    /// InspectDistance и осматривает (Inspect); не проходит - погоня (Chase). После этого момента игрок, переставший
    /// проходить проверку, - тоже погоня. Игрок пропал из виду - бот идёт туда, где видел его последним (GoToLastSeen).
    /// </summary>
    public class NpcApproachState : NpcState
    {
        private const float FaceDegreesPerSecond = 240f;
        private const float RepathInterval = 0.25f;

        private readonly INpcPlayerCheck m_Check;
        private readonly float m_Window;
        private readonly float m_InspectDistance;
        private readonly NpcPace m_Pace;
        private readonly string m_ActionKey;
        private float m_Time;
        private float m_RepathTimer;

        public NpcApproachState(INpcPlayerCheck check, float window, float inspectDistance, NpcPace pace, string actionKey)
        {
            m_Check = check;
            m_Window = window;
            m_InspectDistance = inspectDistance;
            m_Pace = pace;
            m_ActionKey = actionKey;
        }

        public override NpcStateId Id => NpcStateId.Approach;

        public override void Enter(NpcBlackboard blackboard)
        {
            m_Time = 0f;
            m_RepathTimer = 0f;
            NpcNavigation.SetSpeed(blackboard.Agent, blackboard.GetSpeed(m_Pace));
            NpcNavigation.SetStopped(blackboard.Agent, false);
            blackboard.Controller.PlayAnimationSound(m_ActionKey);
        }

        public override NpcStateId? Tick(NpcBlackboard blackboard, float deltaTime)
        {
            if (!blackboard.CanSeePlayer)
            {
                return NpcStateId.GoToLastSeen;
            }

            m_Time += deltaTime;
            bool isWindowOver = m_Time >= m_Window;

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
        }
    }
}
