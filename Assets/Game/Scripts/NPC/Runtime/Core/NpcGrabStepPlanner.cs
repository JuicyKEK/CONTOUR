using Game.Scripts.NPC.Runtime.Data;
using UnityEngine;
using UnityEngine.AI;

namespace Game.Scripts.NPC.Runtime.Core
{
    /// <summary>
    /// Куда бот шагает, когда хватает игрока с места, чтобы бросить (<see cref="NpcGrabThrow"/>): хватит ли броску места и
    /// далеко ли пришлось бы подтягивать игрока.
    /// </summary>
    public sealed class NpcGrabStepPlanner
    {
        // Радиус тела игрока (м), если у него нет CharacterController.
        private const float DefaultBodyRadius = 0.25f;
        // Тело игрока ниже этого над полом не проверяется (порожки, мусор на полу).
        private const float FloorClearance = 0.05f;

        private readonly Transform m_Self;
        private readonly NpcBlackboard m_Blackboard;

        public NpcGrabStepPlanner(Transform self, NpcBlackboard blackboard)
        {
            m_Self = self;
            m_Blackboard = blackboard;
        }

        /// <summary>
        /// Единственный шаг бота, когда он хватает игрока с места (м, в мире; ноль - не шагает). Не длиннее
        /// clip.StepLength и не уходит с NavMesh:
        ///  - вбок, на полосу броска (линия через throwPoint по её направлению) - только если бросок с места упрётся в стену
        ///    или мебель (<see cref="HasRoomForThrow"/>);
        ///  - вперёд, к игроку - только если иначе игрока пришлось бы подтягивать дальше clip.StepFromDistance; на сколько
        ///    хватит остатка шага.
        /// Анимация уже стоит в кадре 0 (по кости глаз - где игрок в анимации).
        /// </summary>
        public Vector3 Plan(NpcThrowClip clip, Transform eye, Transform throwPoint, out string report)
        {
            var position = m_Self.position;
            var rotation = m_Self.rotation;
            var forward = rotation * Vector3.forward;
            var eyeOffset = Quaternion.Inverse(rotation) * (eye.position - position);
            var step = Vector3.zero;

            bool hasRoom = HasRoomForThrow(position, rotation, clip, eyeOffset.y, out float free);
            report = hasRoom ? "бросок с места свободен" : $"бросок с места упрётся через {free:F2} м";

            if (clip.StepLength <= 0f)
            {
                report += ", шаг выключен (StepLength 0)";
                return step;
            }

            if (!hasRoom)
            {
                var lane = throwPoint.position + forward * Vector3.Dot(position - throwPoint.position, forward);
                var side = lane - position;
                side.y = 0f;
                step = Vector3.ClampMagnitude(side, clip.StepLength);
            }

            var player = m_Blackboard.PlayerTransform;
            var pull = player.position - (position + step + rotation * eyeOffset);
            pull.y = 0f;
            float along = Vector3.Dot(pull, forward);

            if (pull.magnitude > clip.StepFromDistance && along > 0f)
            {
                float rest = Mathf.Sqrt(Mathf.Max(0f, clip.StepLength * clip.StepLength - step.sqrMagnitude));
                step += forward * Mathf.Min(along, rest);
            }

            if (TryClampToNavMesh(position, ref step))
            {
                report += ", шаг укорочен краем NavMesh";
            }

            step.y = 0f;
            pull = player.position - (position + step + rotation * eyeOffset);
            pull.y = 0f;
            report += $", шаг {step.magnitude:F2} м, игрока подтягивает на {pull.magnitude:F2} м";
            return step;
        }

        /// <summary>
        /// Шаг кончается на краю NavMesh, если тот ближе. True - шаг укорочен.
        /// </summary>
        private bool TryClampToNavMesh(Vector3 position, ref Vector3 step)
        {
            var agent = m_Blackboard.Agent;

            if (step.sqrMagnitude <= 0.0001f || agent == null)
            {
                return false;
            }

            var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };

            if (!NavMesh.SamplePosition(position, out var from, 0.5f, filter) ||
                !NavMesh.Raycast(from.position, from.position + step, out var hit, filter))
            {
                return false;
            }

            step = hit.position - from.position;
            return true;
        }

        /// <summary>
        /// Хватит ли места броску из этой позиции: тело игрока (капсула радиуса его CharacterController от пола до глаз,
        /// eyeHeight - высота глаз игрока в анимации) от места, где его отпускают (clip.ReleaseEye), летит по направлению
        /// броска столько, сколько длится полёт до пола (по ReleaseEye, ReleaseVelocity и тяготению). Мешает любая стена или
        /// мебель, кроме самого бота и игрока. free - сколько метров по полу свободно.
        /// </summary>
        private bool HasRoomForThrow(Vector3 position, Quaternion rotation, NpcThrowClip clip, float eyeHeight, out float free)
        {
            var player = m_Blackboard.PlayerTransform;
            var body = player.GetComponent<CharacterController>();
            float radius = body != null ? body.radius : DefaultBodyRadius;
            float gravity = Physics.gravity.y < -0.01f ? -Physics.gravity.y : 9.81f;
            float feet = Mathf.Max(0f, clip.ReleaseEye.y - eyeHeight);
            float lift = clip.ReleaseVelocity.y;
            float time = (lift + Mathf.Sqrt(lift * lift + 2f * gravity * feet)) / gravity;
            var velocity = rotation * clip.ReleaseVelocity;
            velocity.y = 0f;
            float length = velocity.magnitude * time;
            free = length;

            if (length <= 0.01f)
            {
                return true;
            }

            var start = position + rotation * new Vector3(clip.ReleaseEye.x, 0f, clip.ReleaseEye.z);
            var bottom = start + Vector3.up * (radius + FloorClearance);
            var top = start + Vector3.up * Mathf.Max(radius + FloorClearance, eyeHeight);
            var hits = Physics.CapsuleCastAll(bottom, top, radius, velocity.normalized, length, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);
            bool hasRoom = true;

            foreach (var hit in hits)
            {
                if (hit.collider.transform.IsChildOf(m_Self) || hit.collider.transform.IsChildOf(player))
                {
                    continue;
                }

                hasRoom = false;
                free = Mathf.Min(free, hit.distance);
            }

            return hasRoom;
        }
    }
}
