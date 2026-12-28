using UnityEngine;
using UnityEngine.AI;

namespace Game.Scripts.NPC.Behaviours.Fearful
{
    /// <summary>
    /// Куда повёрнуто тело на бегу: по ходу, а у самой стены - вдоль неё или от неё, чтобы нос не уходил в стену. Чем быстрее
    /// бежит, тем меньше отклоняется от хода.
    /// </summary>
    public sealed class BodyFacing
    {
        /// <summary>Нос тела впереди середины, м.</summary>
        public const float NoseDistance = 0.8f;

        private const float TailDistance = 0.35f;
        // Заход в стену меньше этого (м) не считается.
        private const float Tolerance = 0.08f;
        // Свободный поворот ищется с этим шагом (градусов) в обе стороны от хода.
        private const float SideStep = 22.5f;
        private const int SideSteps = 8;
        // Бежать на полной скорости задом - всё равно что зайти в стену на столько метров.
        private const float SideCost = 1f;
        // Тело проверяется там, где окажется через столько секунд.
        private const float LeadSeconds = 0.08f;
        // Поворот проверяется на столько градусов вперёд и ждёт, пока тело отойдёт от стены, не дольше стольких секунд.
        private const float SweepStep = 25f;
        private const float MaxHoldSeconds = 0.15f;
        // Из позы отходит от стены не дальше, м.
        private const float MaxStepBack = 0.5f;
        private const float StepBack = 0.1f;

        private readonly float m_HalfWidth;

        private NavMeshQueryFilter m_Filter;
        // На столько (м) стена дальше края NavMesh.
        private float m_WallGap;
        private float m_HeldSeconds;

        public BodyFacing(float halfWidth)
        {
            m_HalfWidth = halfWidth;
        }

        /// <summary>
        /// Повернуть тело к направлению direction, не быстрее Angular Speed агента.
        /// </summary>
        public void Turn(Transform self, NavMeshAgent agent, Vector3 direction, float deltaTime)
        {
            direction.y = 0f;

            if (direction.sqrMagnitude < 0.0001f)
            {
                return;
            }

            SetAgent(agent);
            var velocity = agent.velocity;
            var position = agent.nextPosition + velocity * LeadSeconds;
            float pace = velocity.magnitude / Mathf.Max(0.1f, agent.speed);
            float yaw = self.eulerAngles.y;
            float turn = Mathf.DeltaAngle(yaw, GetFreeYaw(position, Quaternion.LookRotation(direction).eulerAngles.y, pace));
            float step = agent.angularSpeed * deltaTime;

            if (Mathf.Abs(turn) <= step)
            {
                m_HeldSeconds = 0f;
            }
            else if (m_HeldSeconds < MaxHoldSeconds && IsTurnBlocked(position, yaw, turn))
            {
                m_HeldSeconds += deltaTime;
                return;
            }

            self.rotation = Quaternion.Euler(0f, yaw + Mathf.Clamp(turn, -step, step), 0f);
        }

        /// <summary>
        /// Место позади монстра, где его нос не в стене. К игроку не приближается.
        /// </summary>
        public Vector3 GetRoomBehind(CornerQuery query)
        {
            SetAgent(query.Agent);
            var from = query.Agent.nextPosition;
            float yaw = query.Self.eulerAngles.y;
            var forward = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            float minDistance = Mathf.Min(query.DistanceToPlayer(from), query.HoldRadius);
            var room = from;

            for (float step = StepBack; step <= MaxStepBack && GetDepth(room, yaw) > Tolerance; step += StepBack)
            {
                var point = from - forward * step;

                if (NavMesh.Raycast(from, point, out _, m_Filter) || query.DistanceToPlayer(point) < minDistance)
                {
                    break;
                }

                room = point;
            }

            return room;
        }

        private void SetAgent(NavMeshAgent agent)
        {
            m_Filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };
            m_WallGap = NavMesh.GetSettingsByID(agent.agentTypeID).agentRadius;
        }

        // Поворот повёл бы нос глубже в стену, чем сейчас.
        private bool IsTurnBlocked(Vector3 position, float yaw, float turn)
        {
            float depth = GetDepth(position, yaw + Mathf.Clamp(turn, -SweepStep, SweepStep));
            return depth > Tolerance && depth > GetDepth(position, yaw);
        }

        // Поворот по ходу, а если нос тогда в стене - лучший из остальных.
        private float GetFreeYaw(Vector3 position, float desired, float pace)
        {
            float best = desired;
            float bestCost = GetDepth(position, desired);

            for (int i = 1; i <= SideSteps && bestCost > Tolerance; i++)
            {
                float side = SideStep * i;
                float sideCost = side / 180f * pace * SideCost;

                for (int sign = -1; sign <= 1; sign += 2)
                {
                    float cost = GetDepth(position, desired + side * sign) + sideCost;

                    if (cost < bestCost)
                    {
                        best = desired + side * sign;
                        bestCost = cost;
                    }
                }
            }

            return best;
        }

        // На сколько метров тело уходит в стену.
        private float GetDepth(Vector3 position, float yaw)
        {
            var rotation = Quaternion.Euler(0f, yaw, 0f);
            var side = rotation * Vector3.right * m_HalfWidth;
            var nose = rotation * Vector3.forward * NoseDistance;
            var tail = rotation * Vector3.forward * -TailDistance;
            float depth = Mathf.Max(GetDepth(position, nose), GetDepth(position, nose - side));
            depth = Mathf.Max(depth, GetDepth(position, nose + side));
            depth = Mathf.Max(depth, GetDepth(position, tail - side));
            return Mathf.Max(depth, GetDepth(position, tail + side));
        }

        private float GetDepth(Vector3 position, Vector3 offset)
        {
            return NavMesh.Raycast(position, position + offset, out var hit, m_Filter)
                ? Mathf.Max(0f, offset.magnitude - hit.distance - m_WallGap)
                : 0f;
        }
    }
}
