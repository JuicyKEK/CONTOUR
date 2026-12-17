using Game.Scripts.NPC.Runtime.Core;
using Game.Scripts.NPC.Runtime.Interfaces;

namespace Game.Scripts.NPC.Runtime.States
{
    /// <summary>
    /// Осматривает игрока вблизи: действие на месте (как NpcPerformState) с ключом осмотра Seconds секунд, лицом к игроку.
    /// Игрок перестал проходить проверку (INpcPlayerCheck - HoleFace: отвёл взгляд от букета) - погоня без предупреждения;
    /// пропал из виду - бот идёт туда, где видел его последним (GoToLastSeen); осмотр кончился - бот разворачивается и
    /// идёт дальше (спокойное поведение).
    /// </summary>
    public class NpcInspectState : NpcPerformState
    {
        private const float FaceDegreesPerSecond = 240f;

        private readonly INpcPlayerCheck m_Check;
        private readonly float m_Seconds;
        private readonly string m_ActionKey;

        public NpcInspectState(INpcPlayerCheck check, float seconds, string actionKey)
        {
            m_Check = check;
            m_Seconds = seconds;
            m_ActionKey = actionKey;
        }

        public override NpcStateId Id => NpcStateId.Inspect;

        public override void Enter(NpcBlackboard blackboard)
        {
            blackboard.PerformKey = m_ActionKey;
            blackboard.PerformDuration = m_Seconds;
            blackboard.PerformNextState = blackboard.CalmState;
            base.Enter(blackboard);
        }

        public override NpcStateId? Tick(NpcBlackboard blackboard, float deltaTime)
        {
            if (!blackboard.CanSeePlayer)
            {
                return NpcStateId.GoToLastSeen;
            }

            if (!m_Check.IsMet)
            {
                return NpcPlayerCheckReaction.StartChase(blackboard);
            }

            NpcNavigation.FaceTowards(blackboard.Self, blackboard.PlayerTransform.position, FaceDegreesPerSecond, deltaTime);
            return base.Tick(blackboard, deltaTime);
        }
    }
}
