using Game.Scripts.NPC.Runtime.Core;
using Game.Scripts.NPC.Runtime.Interfaces;
using Game.Scripts.NPC.Runtime.States;
using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.HoleFace
{
    /// <summary>
    /// Обход HoleFace (подменяет стандартный Patrol): увидел игрока, который не проходит проверку (не смотрит на букет), -
    /// останавливается и даёт ему время (Notice); игрок смотрит на букет - обход продолжается. Не видит игрока, но услышал
    /// его - бежит на звук (GoToLastSeen). Агрессивный (погоня ещё не снята) - как стандартный обход.
    /// С точки маршрута с вероятностью NearPlayerChance идёт не к следующей по кругу, а к той, что ближе всех к игроку по
    /// пути NavMesh, и дальше обходит маршрут от неё. Вероятность - по текущей ступени (HoleFaceEscalation).
    /// </summary>
    public class HoleFacePatrolState : NpcPatrolState
    {
        private readonly INpcPlayerCheck m_Check;
        private readonly INpcHearing m_Hearing;
        private readonly HoleFaceEscalation m_Escalation;
        private readonly NpcPathMeter m_PathMeter = new();

        public HoleFacePatrolState(INpcPlayerCheck check, INpcHearing hearing, HoleFaceEscalation escalation)
        {
            m_Check = check;
            m_Hearing = hearing;
            m_Escalation = escalation;
        }

        protected override NpcStateId? ReactToPlayer(NpcBlackboard blackboard)
        {
            if (blackboard.IsAggressive)
            {
                return base.ReactToPlayer(blackboard);
            }

            if (blackboard.CanSeePlayer)
            {
                return m_Check.IsMet ? null : NpcStateId.Notice;
            }

            return NpcPlayerCheckReaction.OnPlayerHeard(blackboard, m_Hearing);
        }

        protected override int SelectNextIndex(NpcBlackboard blackboard, int defaultNext)
        {
            if (blackboard.PlayerTransform == null || Random.value >= m_Escalation.Current.NearPlayerChance)
            {
                return defaultNext;
            }

            return FindNearestToPlayerIndex(blackboard, defaultNext);
        }

        // Точка, на которой бот стоит, не в счёт. До игрока не дойти ни от одной - следующая по кругу.
        private int FindNearestToPlayerIndex(NpcBlackboard blackboard, int defaultNext)
        {
            var points = blackboard.PatrolRoute.Points;
            var playerPosition = blackboard.PlayerTransform.position;
            int nearest = defaultNext;
            float nearestLength = float.MaxValue;

            for (int i = 0; i < points.Count; i++)
            {
                var point = points[i].Point;

                if (i == blackboard.CurrentPatrolIndex || point == null)
                {
                    continue;
                }

                if (m_PathMeter.TryMeasure(blackboard.Agent, playerPosition, point.position, out float length) && length < nearestLength)
                {
                    nearestLength = length;
                    nearest = i;
                }
            }

            return nearest;
        }
    }
}
