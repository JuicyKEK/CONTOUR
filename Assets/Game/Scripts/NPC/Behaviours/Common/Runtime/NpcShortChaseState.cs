using System;
using Game.Scripts.NPC.Runtime.Core;
using Game.Scripts.NPC.Runtime.States;

namespace Game.Scripts.NPC.Behaviours.Common
{
    /// <summary>
    /// Погоня без поиска (подменяет Chase): бежит к игроку, пока видит его, дальше - туда, где видел последним. Не видит столько
    /// секунд подряд (или игрок спрятался) - успокаивается и возвращается к своему делу: не ищет и не караулит. Игрока схватил
    /// другой монстр - успокаивается сразу.
    /// </summary>
    public abstract class NpcShortChaseState : NpcChaseState
    {
        private readonly float m_LoseSightSeconds;
        private readonly Func<bool> m_IsPlayerHidden;
        private float m_LostTime;

        protected NpcShortChaseState(float loseSightSeconds, Func<bool> isPlayerHidden)
        {
            m_LoseSightSeconds = loseSightSeconds;
            m_IsPlayerHidden = isPlayerHidden;
        }

        public override void Enter(NpcBlackboard blackboard)
        {
            m_LostTime = 0f;
            base.Enter(blackboard);
        }

        public override NpcStateId? Tick(NpcBlackboard blackboard, float deltaTime)
        {
            if (m_IsPlayerHidden())
            {
                blackboard.CanSeePlayer = false;
            }

            m_LostTime = blackboard.CanSeePlayer ? 0f : m_LostTime + deltaTime;

            if (m_LostTime >= m_LoseSightSeconds || blackboard.Controller.IsPlayerCaptured || IsOutOfReach(blackboard))
            {
                blackboard.Controller.PrepareReturnToCalm();
                return blackboard.CalmState;
            }

            // Добежал до последнего места, а игрока нет: штатная погоня начала бы поиск, а этот стоит, пока не успокоится.
            var next = base.Tick(blackboard, deltaTime);
            return next == NpcStateId.Search ? null : next;
        }

        /// <summary>Игрок там, куда этот монстр не ходит, - погоня кончается сразу.</summary>
        protected virtual bool IsOutOfReach(NpcBlackboard blackboard) => false;
    }
}
