using Game.Scripts.NPC.Runtime.Core;
using Game.Scripts.NPC.Runtime.Interfaces;

namespace Game.Scripts.NPC.Runtime.States
{
    /// <summary>
    /// Заметил игрока: бот останавливается, смотрит на него (ключ действия - например 'Notice') и даёт ему Window секунд
    /// пройти проверку (INpcPlayerCheck - HoleFace: навестись на букет). Прошёл - бот успокаивается и идёт дальше
    /// (спокойное поведение). Не прошёл за это время - идёт к игроку (Approach). Игрок пропал из виду - бот идёт туда, где
    /// видел его последним (GoToLastSeen).
    /// </summary>
    public class NpcNoticeState : NpcState
    {
        private const float FaceDegreesPerSecond = 240f;

        private readonly INpcPlayerCheck m_Check;
        private readonly float m_Window;
        private readonly string m_ActionKey;
        private float m_Time;

        public NpcNoticeState(INpcPlayerCheck check, float window, string actionKey)
        {
            m_Check = check;
            m_Window = window;
            m_ActionKey = actionKey;
        }

        public override NpcStateId Id => NpcStateId.Notice;

        public override void Enter(NpcBlackboard blackboard)
        {
            m_Time = 0f;
            NpcNavigation.Halt(blackboard.Agent);
            blackboard.Controller.PlayAnimationSound(m_ActionKey);
        }

        public override NpcStateId? Tick(NpcBlackboard blackboard, float deltaTime)
        {
            // Проверить игрока бот может, только пока видит его.
            if (!blackboard.CanSeePlayer)
            {
                return NpcStateId.GoToLastSeen;
            }

            if (m_Check.IsMet)
            {
                blackboard.Controller.PrepareReturnToCalm();
                return blackboard.CalmState;
            }

            NpcNavigation.FaceTowards(blackboard.Self, blackboard.PlayerTransform.position, FaceDegreesPerSecond, deltaTime);
            m_Time += deltaTime;
            return m_Time >= m_Window ? NpcStateId.Approach : null;
        }

        public override void Exit(NpcBlackboard blackboard)
        {
            NpcNavigation.SetStopped(blackboard.Agent, false);
        }
    }
}
