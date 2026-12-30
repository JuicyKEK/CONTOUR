using Game.Scripts.NPC.Runtime.Core;

namespace Game.Scripts.NPC.Behaviours.ChainedSuit
{
    /// <summary>
    /// Погоня ChainedSuit со скоростью погони типа бота; на привязи - до её края. Рядом и на той же высоте - убийство (Attack);
    /// на привязи у края - удар цепью (тоже Attack). Не видит дольше Lose Sight Give Up Delay типа - идёт туда, где видел
    /// последним. Игрок ушёл из зоны охоты (рельсовый туннель, галерея за стеклом) - бросает погоню и идёт домой.
    /// </summary>
    public sealed class ChainedSuitChaseState : NpcState
    {
        private readonly ChainedSuitMind m_Mind;
        private float m_LostTime;

        public ChainedSuitChaseState(ChainedSuitMind mind)
        {
            m_Mind = mind;
        }

        public override NpcStateId Id => NpcStateId.Chase;

        public override void Enter(NpcBlackboard blackboard)
        {
            m_LostTime = 0f;
        }

        public override NpcStateId? Tick(NpcBlackboard blackboard, float deltaTime)
        {
            var player = blackboard.PlayerTransform;

            if (player == null)
            {
                return NpcStateId.Patrol;
            }

            if (!m_Mind.IsInHuntArea(player.position) || !m_Mind.Story.IsHuntAllowed)
            {
                blackboard.Controller.LogDebug("игрок вне зоны охоты - идёт домой");
                m_Mind.SetGoal(m_Mind.Home);
                return NpcStateId.GoToLastSeen;
            }

            bool sees = m_Mind.Sees(blackboard);
            m_LostTime = sees ? 0f : m_LostTime + deltaTime;

            if (m_LostTime >= blackboard.Definition.LoseSightGiveUpDelay)
            {
                m_Mind.SetGoal(blackboard.HasLastKnownPlayerPosition ? blackboard.LastKnownPlayerPosition : m_Mind.Self.position);
                return NpcStateId.GoToLastSeen;
            }

            if (m_Mind.CanKill(blackboard) || m_Mind.CanSwing(blackboard))
            {
                return NpcStateId.Attack;
            }

            var target = sees || !blackboard.HasLastKnownPlayerPosition ? player.position : blackboard.LastKnownPlayerPosition;
            ChainedSuitMove.GoTo(blackboard, m_Mind, target, blackboard.Definition.ChaseSpeed);
            return null;
        }
    }
}
