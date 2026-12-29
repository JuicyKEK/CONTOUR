using Game.Scripts.NPC.Runtime.Core;
using UnityEngine;
using UnityEngine.AI;

namespace Game.Scripts.NPC.Behaviours.Shadow
{
    /// <summary>
    /// Насколько место в соседнем коридоре: путь бота к нему не подходит к игроку ближе Route Clearance, по дороге (лицом по
    /// ходу, дальность и угол зрения - из типа бота) и с самого места игрока не видно. Бот не знает, где игрок, - это не
    /// подсказка ему, а правило выбора места «неподалёку», чтобы он не ходил по коридору прямо на игрока.
    /// Для отлучки после загрузки - строже (IsRouteHidden): вся дорога дальше заданного пути и заданной прямой от игрока и ни с
    /// одной её точки игрока не видно. Путь и углы - свои, при подсчёте память не выделяется.
    /// </summary>
    public sealed class ShadowCover
    {
        private const float SampleDistance = 2f;
        private const int MaxCorners = 64;

        private readonly ShadowSettingsSO m_Settings;
        private readonly NavMeshPath m_Path = new();
        private readonly Vector3[] m_Corners = new Vector3[MaxCorners];
        private readonly NpcPathMeter m_Meter = new();

        public ShadowCover(ShadowSettingsSO settings)
        {
            m_Settings = settings;
        }

        /// <summary>
        /// Оценка места: больше - лучше. isCovered - выполнены все три условия. False - пути до места нет.
        /// </summary>
        public bool TryRate(NpcBlackboard blackboard, Vector3 from, Vector3 place, out float score, out bool isCovered)
        {
            score = float.MinValue;
            isCovered = false;
            var agent = blackboard.Agent;
            var player = blackboard.PlayerTransform;

            if (agent == null || player == null)
            {
                return false;
            }

            var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };

            if (!NavMesh.SamplePosition(from, out var start, SampleDistance, filter)
                || !NavMesh.CalculatePath(start.position, place, filter, m_Path)
                || m_Path.status != NavMeshPathStatus.PathComplete)
            {
                return false;
            }

            int count = m_Path.GetCornersNonAlloc(m_Corners);
            float clearance = m_Settings.RouteClearance;
            var playerPosition = player.position;
            float gap = Gap(count, playerPosition);
            bool isPlaceSeen = blackboard.Controller.CanSeePlayerFrom(place);
            bool isRouteSeen = IsRouteSeen(blackboard, count, playerPosition);

            // Важнее всего - не увидеть игрока по дороге, потом - с места, потом - не пройти рядом.
            score = Mathf.Min(gap, clearance) + (isPlaceSeen ? 0f : clearance) + (isRouteSeen ? 0f : 2f * clearance);
            isCovered = gap >= clearance && !isPlaceSeen && !isRouteSeen;
            return true;
        }

        /// <summary>
        /// Вся дорога бота от from до place (через каждые Route Check Step м и само место): по пути по полу не ближе minPath м
        /// к игроку, по прямой (по полу, сквозь стены) - не ближе minStraight м, и ни с одной точки игрока не видно (стоя там
        /// лицом к нему). Бот уже ближе minStraight (игрок подошёл) - годится только дорога от игрока: ни одна точка не ближе,
        /// чем бот сейчас, а само место - не ближе minStraight. Пути до места нет - false. До игрока пути нет (он вне NavMesh
        /// бота) - близость по пути не в счёт, остаются прямая и видимость.
        /// </summary>
        public bool IsRouteHidden(NpcBlackboard blackboard, Vector3 from, Vector3 place, float minPath, float minStraight)
        {
            var agent = blackboard.Agent;
            var player = blackboard.PlayerTransform;

            if (agent == null || player == null)
            {
                return false;
            }

            var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };

            if (!NavMesh.SamplePosition(from, out var start, SampleDistance, filter)
                || !NavMesh.CalculatePath(start.position, place, filter, m_Path)
                || m_Path.status != NavMeshPathStatus.PathComplete)
            {
                return false;
            }

            int count = m_Path.GetCornersNonAlloc(m_Corners);
            var playerPosition = player.position;
            float stepLength = m_Settings.RouteCheckStep;

            if (minStraight > 0f && Flat(playerPosition - place).magnitude < minStraight)
            {
                return false;
            }

            if (count < 2)
            {
                return IsPointHidden(blackboard, place, playerPosition, minPath, minStraight);
            }

            float minRouteStraight = Mathf.Min(minStraight, Flat(playerPosition - m_Corners[0]).magnitude);

            for (int i = 1; i < count; i++)
            {
                var segmentStart = m_Corners[i - 1];
                var segment = m_Corners[i] - segmentStart;
                float length = segment.magnitude;
                int steps = Mathf.Max(1, Mathf.CeilToInt(length / stepLength));

                // Начало отрезка - конец прошлого, его уже проверили.
                for (int k = i == 1 ? 0 : 1; k <= steps; k++)
                {
                    if (!IsPointHidden(blackboard, segmentStart + segment * ((float)k / steps), playerPosition, minPath,
                            minRouteStraight))
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        private bool IsPointHidden(NpcBlackboard blackboard, Vector3 point, Vector3 playerPosition, float minPath, float minStraight)
        {
            float straight = Flat(playerPosition - point).magnitude;

            if (straight < minStraight)
            {
                return false;
            }

            // Прямая не длиннее пути: дальше minPath по прямой - дальше и по пути, мерить не нужно.
            if (straight < minPath
                && m_Meter.TryMeasure(blackboard.Agent, point, playerPosition, out float length) && length < minPath)
            {
                return false;
            }

            return !blackboard.Controller.CanSeePlayerFrom(point);
        }

        private float Gap(int count, Vector3 target)
        {
            float gap = count > 0 ? Flat(target - m_Corners[0]).magnitude : float.MaxValue;

            for (int i = 1; i < count; i++)
            {
                var start = m_Corners[i - 1];
                var step = Flat(m_Corners[i] - start);
                var toTarget = Flat(target - start);
                float part = step.sqrMagnitude > 0.0001f ? Mathf.Clamp01(Vector3.Dot(toTarget, step) / step.sqrMagnitude) : 0f;
                gap = Mathf.Min(gap, (toTarget - step * part).magnitude);
            }

            return gap;
        }

        private bool IsRouteSeen(NpcBlackboard blackboard, int count, Vector3 target)
        {
            var definition = blackboard.Definition;
            float viewDistance = definition.ViewDistance;
            float cosHalf = Mathf.Cos(definition.ViewHalfAngle * Mathf.Deg2Rad);
            float stepLength = m_Settings.RouteCheckStep;

            for (int i = 1; i < count; i++)
            {
                var start = m_Corners[i - 1];
                var segment = m_Corners[i] - start;
                float length = Flat(segment).magnitude;

                if (length < 0.01f)
                {
                    continue;
                }

                var forward = Flat(segment) / length;

                for (float along = 0f; along <= length; along += stepLength)
                {
                    var point = start + segment * (along / length);
                    var toTarget = Flat(target - point);
                    float distance = toTarget.magnitude;

                    if (distance > viewDistance || (distance > 0.01f && Vector3.Dot(forward, toTarget) / distance < cosHalf))
                    {
                        continue;
                    }

                    if (blackboard.Controller.CanSeePlayerFrom(point))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private static Vector3 Flat(Vector3 vector)
        {
            vector.y = 0f;
            return vector;
        }
    }
}
