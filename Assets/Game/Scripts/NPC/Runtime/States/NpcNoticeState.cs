using Game.Scripts.NPC.Runtime.Core;
using Game.Scripts.NPC.Runtime.Interfaces;

namespace Game.Scripts.NPC.Runtime.States
{
    /// <summary>
    /// Заметил игрока: бот останавливается, смотрит на него (ключ действия - например 'Notice') и даёт ему время
    /// (NpcCheckWindow) пройти проверку (INpcPlayerCheck - HoleFace: навестись на букет). Прошёл - бот успокаивается и идёт
    /// дальше (спокойное поведение). Не прошёл за это время - идёт к игроку (Approach). Игрок пропал из виду - бот стоит
    /// лицом туда, где видел его последним, и отсчёт идёт дальше, но решить он может, только когда снова увидит игрока.
    /// Не видел его дольше, чем помнит, - идёт к тому месту (GoToLastSeen).
    /// </summary>
    public class NpcNoticeState : NpcState
    {
        private const float FaceDegreesPerSecond = 240f;

        private readonly INpcPlayerCheck m_Check;
        private readonly NpcCheckWindow m_Window;
        private readonly string m_ActionKey;

        public NpcNoticeState(INpcPlayerCheck check, NpcCheckWindow window, string actionKey)
        {
            m_Check = check;
            m_Window = window;
            m_ActionKey = actionKey;
        }

        public override NpcStateId Id => NpcStateId.Notice;

        public override void Enter(NpcBlackboard blackboard)
        {
            m_Window.Restart();
            NpcNavigation.Halt(blackboard.Agent);
            blackboard.Controller.PlayAnimationSound(m_ActionKey);
        }

        public override NpcStateId? Tick(NpcBlackboard blackboard, float deltaTime)
        {
            if (m_Window.HasForgottenPlayer(blackboard))
            {
                return NpcStateId.GoToLastSeen;
            }

            // Проверить игрока бот может, только пока видит его.
            if (blackboard.CanSeePlayer && m_Check.IsMet)
            {
                blackboard.Controller.PrepareReturnToCalm();
                return blackboard.CalmState;
            }

            // Пока бот видит игрока, это место - сам игрок.
            NpcNavigation.FaceTowards(blackboard.Self, blackboard.LastKnownPlayerPosition, FaceDegreesPerSecond, deltaTime);
            m_Window.Tick(deltaTime);
            return blackboard.CanSeePlayer && m_Window.IsOver ? NpcStateId.Approach : null;
        }

        public override void Exit(NpcBlackboard blackboard)
        {
            NpcNavigation.SetStopped(blackboard.Agent, false);
        }
    }
}
