using System;
using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.HoleFace
{
    /// <summary>
    /// Выбирает HoleFace место в зале: рядом с игроком, с видом на игрока или дальнюю точку маршрута. Из случайных мест
    /// берёт лучшее: чтобы не топтаться на месте, не ходить туда-сюда между двумя местами и не разворачиваться зря.
    /// </summary>
    public sealed class HoleFacePlacePicker
    {
        private const int NearAttempts = 12;
        private const int SightAttempts = 16;
        // Ближе к игроку (м) бот старается подходить, только когда идёт к нему самому: каждый метр ближе - как лишние
        // PassByCost метров пути.
        private const float MinPlayerDistance = 3f;
        private const float PassByCost = 4f;
        // Ближе к боту (м) - он почти на месте.
        private const float MinBotDistance = 2f;
        // Место неподалёку - с запасом (м) до границы: игрок сдвинется на шаг, и оно не станет дальним.
        private const float NearMargin = 1f;
        // На сколько метров дальше "неподалёку" бот ищет место, откуда видно игрока.
        private const float SightMargin = 2f;
        // Бот уже рядом с игроком: лучшая длина пути (м) до следующего места. Короче - топчется, длиннее - идёт в обход.
        private const float NearPathLength = 6f;
        // Недавнее место и разворот назад хуже на столько метров пути.
        private const float RecentCost = 6f;
        private const float TurnBackCost = 4f;
        private const float RecentRadius = 2.5f;

        private readonly IHoleFaceHall m_Hall;
        private readonly float m_NearDistance;
        private readonly Func<float> m_Random;
        private readonly Vector3[] m_Recent = new Vector3[3];
        private int m_RecentCount;

        /// <param name="nearDistance">"Неподалёку от игрока", м.</param>
        /// <param name="random">Случайное число от 0 до 1.</param>
        public HoleFacePlacePicker(IHoleFaceHall hall, float nearDistance, Func<float> random)
        {
            m_Hall = hall;
            m_NearDistance = nearDistance;
            m_Random = random;
        }

        public bool TryPickNear(out Vector3 place)
        {
            // Бот далеко - к игроку он идёт самым коротким путём.
            float bestLength = Distance(m_Hall.Bot, m_Hall.Player) > m_NearDistance ? 0f : NearPathLength;
            float bestCost = float.MaxValue;
            place = default;

            for (int i = 0; i < NearAttempts; i++)
            {
                if (!TryGetPlaceAroundPlayer(m_NearDistance - NearMargin, out var candidate)
                    || !TryMeasure(candidate, out float length, out float playerGap))
                {
                    continue;
                }

                float cost = Mathf.Abs(length - bestLength) + GetPassByCost(playerGap) + GetTurnBackCost(candidate)
                             + GetRecentCost(candidate);

                if (cost < bestCost)
                {
                    bestCost = cost;
                    place = candidate;
                }
            }

            return Remember(place, bestCost);
        }

        /// <summary>Место, где стоит сам игрок. False - к нему не подойти.</summary>
        public bool TryPickPlayer(out Vector3 place)
        {
            return m_Hall.TryGetPlace(m_Hall.Player, out place) && m_Hall.TryMeasurePath(place, out _, out _);
        }

        /// <summary>
        /// Ближайшее по пути место, откуда видно игрока. Игрок в закутке, и издали его не видно, - место рядом с ним.
        /// </summary>
        public bool TryPickSight(out Vector3 place)
        {
            float bestCost = float.MaxValue;
            place = default;

            for (int i = -1; i < m_Hall.RouteCount + SightAttempts; i++)
            {
                if (!TryGetSightCandidate(i, out var candidate)
                    || !m_Hall.CanSeePlayerFrom(candidate)
                    || !TryMeasure(candidate, out float length, out float playerGap))
                {
                    continue;
                }

                float cost = length + GetPassByCost(playerGap) + GetTurnBackCost(candidate);

                if (cost < bestCost)
                {
                    bestCost = cost;
                    place = candidate;
                }
            }

            return Remember(place, bestCost);
        }

        /// <summary>Следующая по кругу точка маршрута, которая не рядом с игроком. False - все рядом с ним.</summary>
        public bool TryPickAway(int nextIndex, out int index)
        {
            index = nextIndex;

            for (int i = 0; i < m_Hall.RouteCount; i++)
            {
                index = (nextIndex + i) % m_Hall.RouteCount;
                var point = m_Hall.GetRoutePoint(index);

                if (Distance(point, m_Hall.Player) > m_NearDistance && TryMeasure(point, out _, out _))
                {
                    return true;
                }
            }

            return false;
        }

        // Место самого игрока, все точки маршрута, потом случайные места вокруг игрока.
        private bool TryGetSightCandidate(int index, out Vector3 place)
        {
            if (index < 0)
            {
                return m_Hall.TryGetPlace(m_Hall.Player, out place);
            }

            if (index >= m_Hall.RouteCount)
            {
                return TryGetPlaceAroundPlayer(m_NearDistance + SightMargin, out place);
            }

            place = m_Hall.GetRoutePoint(index);
            return true;
        }

        private bool TryGetPlaceAroundPlayer(float maxDistance, out Vector3 place)
        {
            float angle = m_Random() * 2f * Mathf.PI;
            float distance = Mathf.Lerp(MinPlayerDistance, maxDistance, m_Random());
            var point = m_Hall.Player + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * distance;
            return m_Hall.TryGetPlace(point, out place) && Distance(place, m_Hall.Player) >= MinPlayerDistance;
        }

        private bool TryMeasure(Vector3 place, out float length, out float playerGap)
        {
            length = 0f;
            playerGap = 0f;
            return Distance(place, m_Hall.Bot) >= MinBotDistance && m_Hall.TryMeasurePath(place, out length, out playerGap);
        }

        private static float GetPassByCost(float playerGap)
        {
            return Mathf.Max(0f, MinPlayerDistance - playerGap) * PassByCost;
        }

        private float GetRecentCost(Vector3 place)
        {
            float cost = 0f;

            for (int i = 0; i < Mathf.Min(m_RecentCount, m_Recent.Length); i++)
            {
                if (Distance(place, m_Recent[i]) < RecentRadius)
                {
                    cost += RecentCost;
                }
            }

            return cost;
        }

        private float GetTurnBackCost(Vector3 place)
        {
            return Vector3.Dot(place - m_Hall.Bot, m_Hall.BotForward) < 0f ? TurnBackCost : 0f;
        }

        private bool Remember(Vector3 place, float cost)
        {
            if (cost >= float.MaxValue)
            {
                return false;
            }

            m_Recent[m_RecentCount % m_Recent.Length] = place;
            m_RecentCount++;
            return true;
        }

        private static float Distance(Vector3 a, Vector3 b)
        {
            a.y = b.y;
            return Vector3.Distance(a, b);
        }
    }
}
