using Game.Scripts.NPC.Runtime.Core;
using UnityEngine;
using UnityEngine.AI;

namespace Game.Scripts.NPC.Behaviours.Fearful
{
    /// <summary>
    /// Ведёт монстра по пути тела (BodyPath): сам агент срезает углы вплотную к стенам, а на полном ходу его выносит в них.
    /// Тело повёрнуто туда, где через шаг окажется нос, - он идёт по тому же пути; у стены поворот выбирает BodyFacing. К концу
    /// пути тормозит, как агент.
    /// </summary>
    public sealed class BodyPathRunner
    {
        // Бежит к точке пути на столько метров впереди.
        private const float LookAhead = 0.4f;
        // За столько метров до цели останавливает уже агент.
        private const float HandOverDistance = 0.15f;
        // Дальше этого (м) от пути место на нём ищется заново.
        private const float LostDistance = 0.6f;
        // Насколько вперёд по пути ищется место тела, м.
        private const float SearchDistance = 2f;
        // Чем круче поворот, тем медленнее: на развороте - эта доля полной скорости.
        private const float ReverseSpeed = 0.2f;
        // Быстрее этого (градусов в секунду) направление бега не меняется.
        private const float TurnRate = 540f;
        // Круче этого (градусов) - разворот. Игрок ближе NearPlayer (м) - дугой в его сторону не разворачивается.
        private const float ReverseAngle = 90f;
        private const float NearPlayer = 2.5f;
        private const float MinSpeed = 0.1f;

        private readonly BodyClearance m_Clearance;
        private readonly BodyFacing m_Facing;
        private readonly BodyPath m_Path = new();
        private readonly BodyPath m_Rest = new();

        private bool m_HasPath;
        private bool m_IsLeading;
        // Место тела на пути и точка пути, к которой оно движется.
        private Vector3 m_Place;
        private int m_Next;

        public BodyPathRunner(BodyClearance clearance, float halfWidth)
        {
            m_Clearance = clearance;
            m_Facing = new BodyFacing(halfWidth);
        }

        /// <summary>
        /// Поза снимается: тело сначала отходит от стены и только потом поворачивается по пути.
        /// </summary>
        public void LeavePose(NpcBlackboard blackboard, CornerQuery query)
        {
            if (blackboard.Controller.IsPosed && NpcNavigation.IsReady(query.Agent))
            {
                query.Agent.nextPosition = m_Facing.GetRoomBehind(query);
            }
        }

        /// <summary>
        /// Бежать к цели. False - агент не готов.
        /// </summary>
        public bool TryStart(CornerQuery query, Vector3 target)
        {
            if (!NpcNavigation.TrySetDestination(query.Agent, target))
            {
                return false;
            }

            m_HasPath = m_Clearance.TryBuild(query, query.Agent.nextPosition, target, true, m_Path) && m_Path.Count > 1;
            m_Place = m_Path.Points[0];
            m_Next = 1;
            return true;
        }

        public void Tick(NpcBlackboard blackboard, float deltaTime)
        {
            var agent = blackboard.Agent;

            // Путь ещё считается, дверь закрыта или монстр выходит из позы - ведёт не он.
            if (!m_HasPath || !NpcNavigation.IsReady(agent) || !agent.updatePosition || agent.isStopped || agent.pathPending ||
                !agent.hasPath)
            {
                Release(agent);
                return;
            }

            Locate(agent.nextPosition);

            float left = GetDistanceLeft();

            if (left <= HandOverDistance)
            {
                Release(agent);
                return;
            }

            m_IsLeading = true;
            agent.updateRotation = false;
            Lead(agent, left, blackboard.PlayerTransform, deltaTime);
            m_Facing.Turn(blackboard.Self, agent, GetPointAhead(BodyFacing.NoseDistance) - agent.nextPosition, deltaTime);
        }

        /// <summary>
        /// Дальше ведёт агент - с той же скорости.
        /// </summary>
        public void Release(NavMeshAgent agent)
        {
            if (m_IsLeading && agent != null)
            {
                agent.updateRotation = true;
            }

            m_IsLeading = false;
        }

        /// <summary>
        /// Остаток пути: от монстра до цели. False - пути нет или на нём появилось препятствие.
        /// </summary>
        public bool TryGetRest(CornerQuery query, out BodyPath rest)
        {
            var agent = query.Agent;
            rest = m_Rest;
            rest.Cut(0);

            if (!m_HasPath || !NpcNavigation.IsReady(agent))
            {
                return false;
            }

            Locate(agent.nextPosition);
            rest.TryAdd(agent.nextPosition);

            for (int i = m_Next; i < m_Path.Count; i++)
            {
                if (NavMesh.Raycast(rest.Last, m_Path.Points[i], out _, query.Filter))
                {
                    return false;
                }

                rest.TryAdd(m_Path.Points[i], m_Path.IsTurn(i));
            }

            return true;
        }

        /// <summary>
        /// По остатку пути ещё можно бежать: его не занял игрок и не перегородило кресло.
        /// </summary>
        public bool IsRestSafe(CornerQuery query)
        {
            return TryGetRest(query, out var rest) && CornerPaths.IsSafe(query, rest, true, out _, out _);
        }

        private void Lead(NavMeshAgent agent, float left, Transform player, float deltaTime)
        {
            var target = Flat(GetPointAhead(LookAhead) - agent.nextPosition).normalized;
            var velocity = Flat(agent.velocity);
            float speed = velocity.magnitude;
            var heading = speed > MinSpeed ? velocity / speed : target;
            float turn = Vector3.Angle(heading, Flat(GetPointAhead(BodyFacing.NoseDistance) - agent.nextPosition));
            float maxSpeed = agent.speed * Mathf.Max(ReverseSpeed, 1f - turn / 180f);
            // К концу пути тормозит, как агент.
            maxSpeed = Mathf.Min(maxSpeed, Mathf.Sqrt(2f * agent.acceleration * left));
            target = TurnFromPlayer(heading, target, agent.nextPosition, player);
            heading = Vector3.RotateTowards(heading, target, TurnRate * Mathf.Deg2Rad * deltaTime, 0f);
            agent.velocity = heading * Mathf.MoveTowards(speed, maxSpeed, agent.acceleration * deltaTime);
        }

        // На бегу разворот занимает больше полуметра: рядом с игроком дуга идёт от него, а не через него.
        private static Vector3 TurnFromPlayer(Vector3 heading, Vector3 target, Vector3 position, Transform player)
        {
            if (player == null || Vector3.Angle(heading, target) < ReverseAngle)
            {
                return target;
            }

            var toPlayer = Flat(player.position - position);
            var side = Vector3.Cross(Vector3.up, heading);
            float playerSide = Mathf.Sign(Vector3.Dot(side, toPlayer));
            bool isAway = toPlayer.sqrMagnitude > NearPlayer * NearPlayer || Vector3.Dot(side, target) * playerSide <= 0f;
            return isAway ? target : side * -playerSide;
        }

        // Ближайшее к телу место пути, не дальше SearchDistance впереди прежнего.
        private void Locate(Vector3 position)
        {
            if (Flat(position - m_Place).sqrMagnitude > LostDistance * LostDistance)
            {
                m_Place = m_Path.Points[0];
                m_Next = 1;
                Search(position, float.PositiveInfinity);
                return;
            }

            Search(position, SearchDistance);
        }

        private void Search(Vector3 position, float distance)
        {
            var from = m_Place;
            float best = float.MaxValue;

            for (int i = m_Next; i < m_Path.Count && distance > 0f; i++)
            {
                var to = m_Path.Points[i];
                CornerPaths.DistanceToSegment(position, from, to, out float along);
                var place = Vector3.Lerp(from, to, along);
                float away = Flat(position - place).sqrMagnitude;

                if (away < best)
                {
                    best = away;
                    m_Next = i;
                    m_Place = place;
                }

                distance -= Vector3.Distance(from, to);
                from = to;
            }
        }

        private float GetDistanceLeft()
        {
            float left = Vector3.Distance(m_Place, m_Path.Points[m_Next]);

            for (int i = m_Next + 1; i < m_Path.Count; i++)
            {
                left += Vector3.Distance(m_Path.Points[i - 1], m_Path.Points[i]);
            }

            return left;
        }

        private Vector3 GetPointAhead(float distance)
        {
            var from = m_Place;

            for (int i = m_Next; i < m_Path.Count; i++)
            {
                float length = Vector3.Distance(from, m_Path.Points[i]);

                if (length >= distance)
                {
                    return Vector3.Lerp(from, m_Path.Points[i], distance / length);
                }

                distance -= length;
                from = m_Path.Points[i];
            }

            return m_Path.Last;
        }

        private static Vector3 Flat(Vector3 vector)
        {
            vector.y = 0f;
            return vector;
        }
    }
}
