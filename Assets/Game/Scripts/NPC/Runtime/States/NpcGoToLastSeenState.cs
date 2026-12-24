using Game.Scripts.NPC.Runtime.Core;
using Game.Scripts.NPC.Runtime.Interfaces;
using UnityEngine.AI;

namespace Game.Scripts.NPC.Runtime.States
{
    /// <summary>
    /// Идёт (бегом - Pace) туда, где видел игрока последним или услышал его (NpcBlackboard.LastKnownPlayerPosition; игрок
    /// стоял вне NavMesh бота - к ближайшему месту NavMesh), как по команде MoveTo: двери на пути открывает. В пути на новые
    /// звуки не отвлекается. Увидел игрока по пути или на месте - всё сначала, как при встрече
    /// (INpcPlayerCheck: проходит - спокойное поведение, нет - Notice). Дошёл и не видит - осматривается по сторонам
    /// (NpcController.LookAround) LookAroundSeconds секунд, потом - AfterLookAround (поиск вокруг этого места: центр поиска -
    /// это же место).
    /// </summary>
    public class NpcGoToLastSeenState : NpcMoveToState
    {
        // В каком радиусе (м) от места игрока искать место на NavMesh бота.
        private const float TargetSampleDistance = 2f;

        private readonly INpcPlayerCheck m_Check;
        private readonly NpcPace m_Pace;
        private readonly float m_LookAroundSeconds;
        private readonly float m_LookAroundAngle;
        private readonly float m_LookAroundPeriod;
        private readonly string m_LookAroundKey;
        private readonly NpcStateId m_AfterLookAround;

        public NpcGoToLastSeenState(INpcPlayerCheck check, NpcPace pace, float lookAroundSeconds, float lookAroundAngle,
            float lookAroundPeriod, string lookAroundKey, NpcStateId afterLookAround)
        {
            m_Check = check;
            m_Pace = pace;
            m_LookAroundSeconds = lookAroundSeconds;
            m_LookAroundAngle = lookAroundAngle;
            m_LookAroundPeriod = lookAroundPeriod;
            m_LookAroundKey = lookAroundKey;
            m_AfterLookAround = afterLookAround;
        }

        public override NpcStateId Id => NpcStateId.GoToLastSeen;

        public override void Enter(NpcBlackboard blackboard)
        {
            var target = blackboard.HasLastKnownPlayerPosition ? blackboard.LastKnownPlayerPosition : blackboard.Self.position;

            // Игрок мог стоять там, куда бот не встанет (у стены, у прилавка - NavMesh бота туда не доходит): цель - ближайшее
            // место NavMesh. Иначе бот встал бы у края NavMesh и не считал бы, что дошёл (MoveTo ждёт подхода на метр).
            var agent = blackboard.Agent;

            if (agent != null && NavMesh.SamplePosition(target, out var hit, TargetSampleDistance, agent.areaMask))
            {
                target = hit.position;
            }

            blackboard.MoveTarget = target;
            blackboard.MoveTargetRotation = null;
            blackboard.MovePace = m_Pace;
            blackboard.MoveTargetKey = null;
            blackboard.IsMoveExact = false;
            blackboard.SearchCenter = target;
            base.Enter(blackboard);
        }

        public override NpcStateId? Tick(NpcBlackboard blackboard, float deltaTime)
        {
            var seen = NpcPlayerCheckReaction.OnPlayerSeen(blackboard, m_Check);

            if (seen.HasValue)
            {
                return seen;
            }

            var next = base.Tick(blackboard, deltaTime);

            if (next != NpcStateId.Idle)
            {
                return next;
            }

            // Дошёл, игрока не видно: осмотр - действие на месте (Perform), после него - AfterLookAround.
            blackboard.Controller.LookAround(m_LookAroundSeconds, m_LookAroundAngle, m_LookAroundPeriod, m_LookAroundKey, m_AfterLookAround);
            return null;
        }
    }
}
