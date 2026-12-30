using Game.Scripts.NPC.Runtime.Core;

namespace Game.Scripts.NPC.Behaviours.ChainedSuit
{
    /// <summary>
    /// Спокойное состояние ChainedSuit (вместо обхода): стоит и слушает. Увидел игрока - погоня; услышал шаг (когда цепи стихли) или
    /// лебёдку - идёт туда (GoToLastSeen). На привязи стоит в Leashed_Idle (за левую руку) или Leashed_Idle_R (за правую).
    /// Пришёл на шум лебёдки - Noise Listen Seconds стоит в центре её круга и слушает: шагов и шума не слушает, за игроком не идёт,
    /// но убьёт, если тот подошёл вплотную. Это окно, чтобы дёрнуть рычаг.
    /// </summary>
    public sealed class ChainedSuitListenState : NpcState
    {
        private readonly ChainedSuitMind m_Mind;

        public ChainedSuitListenState(ChainedSuitMind mind)
        {
            m_Mind = mind;
        }

        public override NpcStateId Id => NpcStateId.Patrol;

        public override void Enter(NpcBlackboard blackboard)
        {
            NpcNavigation.Halt(blackboard.Agent);

            if (m_Mind.Bonds.IsLeashed)
            {
                m_Mind.Body.Play(m_Mind.LeashedIdleKey);
            }
        }

        public override NpcStateId? Tick(NpcBlackboard blackboard, float deltaTime)
        {
            if (m_Mind.IsInListenWindow)
            {
                return m_Mind.CanKill(blackboard) ? NpcStateId.Attack : null;
            }

            if (m_Mind.Sees(blackboard))
            {
                return NpcStateId.Chase;
            }

            if (m_Mind.Ears.TryHear(out var place, out bool isMachine))
            {
                blackboard.Controller.LogDebug(isMachine ? "услышал механизм" : "услышал шаги");

                if (isMachine)
                {
                    m_Mind.NoticeMachine(place);
                }

                m_Mind.SetGoal(place, isMachine);
                return NpcStateId.GoToLastSeen;
            }

            return null;
        }
    }
}
