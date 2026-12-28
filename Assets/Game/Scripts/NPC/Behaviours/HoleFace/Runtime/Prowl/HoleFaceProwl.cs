using System;
using Game.Scripts.NPC.Runtime.Core;
using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.HoleFace
{
    /// <summary>
    /// Куда HoleFace идёт в обходе (HoleFaceProwlSettings): подошёл срок - к самому игроку или туда, откуда его видно; иначе
    /// ходит неподалёку от игрока, а накопив время на отлучку (HoleFaceNearShare) - к дальним точкам маршрута. Игрок тоже
    /// ходит, поэтому цель проверяется и по пути.
    /// </summary>
    public sealed class HoleFaceProwl
    {
        // Как часто (с) бот по пути проверяет, годится ли ещё его цель.
        private const float CheckInterval = 1f;
        // Ближе этого (м) - бот подошёл к самому игроку.
        private const float VisitDistance = 2f;
        // Подойти к игроку не вышло столько секунд (игрок уходит, до него нет пути) - бот пробует в следующий срок.
        private const float VisitGiveUpSeconds = 30f;
        // Игрок отошёл от места, куда бот к нему идёт, на столько метров - бот идёт уже туда, где игрок сейчас.
        private const float VisitShift = 1f;
        // На столько секунд раньше срока бот идёт туда, откуда видно игрока: дорога занимает время.
        private const float SightLeadSeconds = 4f;

        private readonly IHoleFaceHall m_Hall;
        private readonly HoleFacePlacePicker m_Picker;
        private readonly HoleFaceNearShare m_Share;
        private readonly HoleFaceProwlTimer m_Sight;
        private readonly HoleFaceProwlTimer m_Visit;
        private readonly float m_NearDistance;
        private Vector3 m_Place;
        private bool m_HasPlace; // нет - идёт к точке маршрута
        private float m_CheckTimer;
        private bool m_IsSubstitute; // задуманное не вышло: до прихода на место бот к нему не возвращается

        /// <param name="random">Случайное число от 0 до 1.</param>
        public HoleFaceProwl(IHoleFaceHall hall, HoleFaceProwlSettings settings, Func<float> random)
        {
            m_Hall = hall;
            m_NearDistance = settings.NearDistance;
            m_Picker = new HoleFacePlacePicker(hall, settings.NearDistance, random);
            m_Share = new HoleFaceNearShare(settings.NearShare);
            m_Sight = new HoleFaceProwlTimer(settings.SightSeconds, settings.Spread, random);
            m_Visit = new HoleFaceProwlTimer(settings.VisitSeconds, settings.Spread, random);
        }

        /// <summary>Зачем бот идёт туда, куда идёт.</summary>
        public HoleFaceGoal Goal { get; private set; }

        /// <summary>Мини-игра идёт ещё deltaTime секунд, что бы бот ни делал.</summary>
        public void TrackDistance(float distanceToPlayer, float deltaTime)
        {
            m_Share.Tick(distanceToPlayer <= m_NearDistance, deltaTime);
        }

        /// <summary>Бот в обходе ещё deltaTime секунд. True - идти, куда он шёл, больше незачем: пора выбрать снова.</summary>
        public bool Tick(bool canSeePlayer, float distanceToPlayer, float deltaTime)
        {
            m_Sight.Tick(deltaTime);
            m_Visit.Tick(deltaTime);

            if (canSeePlayer)
            {
                m_Sight.Restart();
            }

            bool isBesidePlayer = canSeePlayer && distanceToPlayer <= VisitDistance;

            if (isBesidePlayer || m_Visit.Left < -VisitGiveUpSeconds)
            {
                m_Visit.Restart();
            }

            m_CheckTimer -= deltaTime;

            // Подошёл к игроку - дальше сразу, а не к нему вплотную.
            if (m_CheckTimer > 0f && !(isBesidePlayer && Goal == HoleFaceGoal.Visit))
            {
                return false;
            }

            m_CheckTimer = CheckInterval;
            return IsGoalOutdated();
        }

        /// <summary>Бот осматривал игрока или гнался за ним: подходить к нему скоро незачем.</summary>
        public void PostponeVisit()
        {
            m_Visit.Restart();
        }

        /// <param name="nextIndex">Следующая по кругу точка маршрута.</param>
        public NpcPatrolTarget SelectNext(int nextIndex)
        {
            // Дошёл туда, где стоял игрок, а его не видит.
            if (Goal == HoleFaceGoal.Visit && Distance(m_Hall.Bot, m_Place) <= VisitShift)
            {
                m_Visit.Restart();
            }

            m_CheckTimer = CheckInterval;
            var goal = SelectGoal();
            m_IsSubstitute = !TryGetTarget(goal, nextIndex, out var target);

            // К игроку не подойти, вида на него нет, дальних точек нет - пока ходит рядом.
            if (m_IsSubstitute)
            {
                goal = HoleFaceGoal.Near;
                m_HasPlace = m_Picker.TryPickNear(out m_Place);
                target = m_HasPlace ? NpcPatrolTarget.At(m_Place) : NpcPatrolTarget.RoutePoint(nextIndex);
            }

            Goal = goal;
            return target;
        }

        public void Reset()
        {
            m_Share.Reset();
            m_Sight.Restart();
            m_Visit.Restart();
        }

        private bool TryGetTarget(HoleFaceGoal goal, int nextIndex, out NpcPatrolTarget target)
        {
            if (goal == HoleFaceGoal.Away)
            {
                bool hasPoint = m_Picker.TryPickAway(nextIndex, out int index);
                target = NpcPatrolTarget.RoutePoint(index);
                return hasPoint;
            }

            m_HasPlace = goal switch
            {
                HoleFaceGoal.Visit => m_Picker.TryPickPlayer(out m_Place),
                HoleFaceGoal.Sight => m_Picker.TryPickSight(out m_Place),
                _ => m_Picker.TryPickNear(out m_Place)
            };

            target = NpcPatrolTarget.At(m_Place);
            return m_HasPlace;
        }

        private HoleFaceGoal SelectGoal()
        {
            if (m_Visit.Left <= 0f)
            {
                return HoleFaceGoal.Visit;
            }

            if (m_Sight.Left <= SightLeadSeconds)
            {
                return HoleFaceGoal.Sight;
            }

            return m_Share.CanBeAway ? HoleFaceGoal.Away : HoleFaceGoal.Near;
        }

        private bool IsGoalOutdated()
        {
            var goal = SelectGoal();

            switch (Goal)
            {
                case HoleFaceGoal.Visit:
                    return goal != HoleFaceGoal.Visit || Distance(m_Place, m_Hall.Player) > VisitShift;

                // Игрока уже увидел - доходит, куда шёл, если шёл не к нему самому.
                case HoleFaceGoal.Sight:
                    return goal == HoleFaceGoal.Visit
                           || (goal == HoleFaceGoal.Sight
                               ? !m_Hall.CanSeePlayerFrom(m_Place)
                               : Distance(m_Place, m_Hall.Player) < VisitDistance);

                case HoleFaceGoal.Away:
                    return goal != HoleFaceGoal.Away;

                default:
                    return !m_IsSubstitute && (goal == HoleFaceGoal.Visit || goal == HoleFaceGoal.Sight)
                           || m_HasPlace && Distance(m_Place, m_Hall.Player) > m_NearDistance;
            }
        }

        private static float Distance(Vector3 a, Vector3 b)
        {
            a.y = b.y;
            return Vector3.Distance(a, b);
        }
    }
}
