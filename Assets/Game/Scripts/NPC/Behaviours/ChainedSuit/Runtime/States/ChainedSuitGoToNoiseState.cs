using Game.Scripts.NPC.Runtime.Core;

namespace Game.Scripts.NPC.Behaviours.ChainedSuit
{
    /// <summary>
    /// Идёт туда, где услышал (Goal: шаг, лебёдка, место, где потерял игрока, или дом, если игрок ушёл из зоны охоты), со скоростью
    /// поиска типа бота; на привязи - до её края. По пути слышит только механизмы (цепи звенят) - к ближнему звучащему поворачивает.
    /// Увидел игрока - погоня. Дошёл - встаёт и слушает (Patrol); дошёл до шума лебёдки (центр её круга) - слушает там Noise Listen
    /// Seconds, не отвлекаясь.
    /// </summary>
    public sealed class ChainedSuitGoToNoiseState : NpcState
    {
        private readonly ChainedSuitMind m_Mind;

        public ChainedSuitGoToNoiseState(ChainedSuitMind mind)
        {
            m_Mind = mind;
        }

        public override NpcStateId Id => NpcStateId.GoToLastSeen;

        public override void Enter(NpcBlackboard blackboard)
        {
            ChainedSuitMove.GoTo(blackboard, m_Mind, m_Mind.Goal, blackboard.Definition.SearchSpeed);
        }

        public override NpcStateId? Tick(NpcBlackboard blackboard, float deltaTime)
        {
            if (m_Mind.Sees(blackboard))
            {
                return NpcStateId.Chase;
            }

            if (m_Mind.Ears.TryHear(out var place, out bool isMachine))
            {
                if (isMachine)
                {
                    m_Mind.NoticeMachine(place);
                }

                m_Mind.SetGoal(place, isMachine);
            }

            ChainedSuitMove.GoTo(blackboard, m_Mind, m_Mind.Goal, blackboard.Definition.SearchSpeed);

            if (!ChainedSuitMove.HasArrived(blackboard, m_Mind, m_Mind.Goal))
            {
                return null;
            }

            if (m_Mind.IsGoalMachine)
            {
                m_Mind.ListenUntil = UnityEngine.Time.time + m_Mind.Settings.NoiseListenSeconds;
                blackboard.Controller.LogDebug($"у лебёдки: слушает {m_Mind.Settings.NoiseListenSeconds:0.#} с");
            }

            return NpcStateId.Patrol;
        }

        public override void Exit(NpcBlackboard blackboard)
        {
            NpcNavigation.Halt(blackboard.Agent);
        }
    }
}
