using UnityEngine;

namespace Game.Scripts.NPC.Runtime.Core
{
    /// <summary>
    /// Что бот знает об игроке: каждый кадр обновляет в <see cref="NpcBlackboard"/>, видит ли его бот, где и как давно видел
    /// последним и далеко ли он. И по запросу - нет ли между ними препятствий.
    /// </summary>
    public sealed class NpcPlayerTracker
    {
        // Грудь бота для луча "между ботом и игроком нет препятствий" - доля высоты агента.
        private const float ChestHeightFraction = 0.75f;
        // Высота бота (м), если агента нет.
        private const float DefaultHeight = 1.8f;
        private static readonly RaycastHit[] s_LineHits = new RaycastHit[16];

        private readonly NpcBlackboard m_Blackboard;
        private readonly NpcPerception m_Perception;

        // Игрок и его тело для луча: тело ищется один раз на игрока.
        private Transform m_LinePlayer;
        private CharacterController m_LinePlayerBody;

        public NpcPlayerTracker(NpcBlackboard blackboard, NpcPerception perception)
        {
            m_Blackboard = blackboard;
            m_Perception = perception;
        }

        public void Tick(float deltaTime)
        {
            var player = m_Blackboard.PlayerTransform;

            if (player == null)
            {
                m_Blackboard.CanSeePlayer = false;
                m_Blackboard.DistanceToPlayer = float.MaxValue;
                return;
            }

            var npc = m_Blackboard.Controller;
            bool canSee = m_Perception.CanSee(player, out float distance);
            m_Blackboard.DistanceToPlayer = npc.IsClimbing ? Vector3.Distance(npc.BodyPosition, player.position) : distance;

            if (canSee && !m_Blackboard.CanSeePlayer)
            {
                npc.LogDebug("видит игрока");
            }
            else if (!canSee && m_Blackboard.CanSeePlayer)
            {
                npc.LogDebug("потерял игрока из виду");
            }

            m_Blackboard.CanSeePlayer = canSee;

            if (canSee)
            {
                m_Blackboard.LastKnownPlayerPosition = player.position;
                m_Blackboard.HasLastKnownPlayerPosition = true;
                m_Blackboard.TimeSincePlayerLastSeen = 0f;
            }
            else
            {
                m_Blackboard.TimeSincePlayerLastSeen += deltaTime;
            }
        }

        /// <summary>
        /// Между грудью бота и игроком нет препятствий: луч от груди бота до середины тела игрока не задевает
        /// коллайдеры окружения (свои коллайдеры бота и тело игрока не в счёт).
        /// </summary>
        public bool HasClearLine()
        {
            var player = m_Blackboard.PlayerTransform;

            if (player == null)
            {
                return false;
            }

            if (m_LinePlayer != player)
            {
                m_LinePlayer = player;
                m_LinePlayerBody = player.GetComponent<CharacterController>();
            }

            var self = m_Blackboard.Self;
            var agent = m_Blackboard.Agent;
            var target = m_LinePlayerBody != null && m_LinePlayerBody.enabled
                ? m_LinePlayerBody.bounds.center
                : player.position + Vector3.up;
            var chest = m_Blackboard.Controller.BodyPosition +
                        Vector3.up * ((agent != null ? agent.height : DefaultHeight) * ChestHeightFraction);
            var toTarget = target - chest;
            float length = toTarget.magnitude;

            if (length < 0.01f)
            {
                return true;
            }

            int count = Physics.RaycastNonAlloc(chest, toTarget / length, s_LineHits, length, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);

            for (int i = 0; i < count; i++)
            {
                var hitTransform = s_LineHits[i].transform;

                if (!hitTransform.IsChildOf(self) && hitTransform != player && !hitTransform.IsChildOf(player))
                {
                    return false;
                }
            }

            return true;
        }
    }
}
