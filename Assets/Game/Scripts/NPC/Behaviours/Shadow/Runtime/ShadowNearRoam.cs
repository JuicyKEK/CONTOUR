using Game.Scripts.NPC.Runtime.Core;
using UnityEngine;
using UnityEngine.AI;

namespace Game.Scripts.NPC.Behaviours.Shadow
{
    /// <summary>
    /// Брожение ElevatorShadow: не зная, где игрок, бот держится не дальше Near Distance от него по полу (путь по NavMesh, а
    /// не прямая) заданную долю времени, остальное время уходит дальше Away Min Distance. Доля - тем же счётом, что у
    /// HoleFace, но запас на отлучку свой, из настроек (ShadowNearShare). Время рядом идёт, что бы бот ни делал.
    /// «Неподалёку» - по соседним коридорам: из мест бот предпочитает те, куда путь не идёт мимо игрока и откуда его не
    /// видно (ShadowCover); иногда (Open Approach Chance за заход) берёт место, не выбирая, и может пройти мимо игрока.
    /// Первые Start Away Seconds после загрузки - отлучка, и доля не считается; увидел или услышал игрока - отлучка кончается.
    /// В отлучку после загрузки годится только место, вся дорога к которому не ближе Away Min Distance к игроку по пути, не
    /// ближе Start Away Clearance по прямой (сколько слышно шаг по воде плюс запас) и ни с одной точки которой его не видно
    /// (ShadowCover.IsRouteHidden); такого нет - бот стоит (TryPick даёт false).
    /// </summary>
    public sealed class ShadowNearRoam
    {
        private const float SampleDistance = 2f;

        private readonly ShadowSettingsSO m_Settings;
        private readonly ShadowNearShare m_Share;
        private readonly ShadowCover m_Cover;
        private readonly NpcPathMeter m_Meter = new();
        private bool m_WasAway = true;
        private bool m_IsOpenApproach;
        private float m_CheckTimer;
        private float m_NearTime;
        private float m_TotalTime;
        private float m_StartAwayLeft;

        public ShadowNearRoam(ShadowSettingsSO settings)
        {
            m_Settings = settings;
            m_StartAwayLeft = settings.StartAwaySeconds;
            m_Share = new ShadowNearShare(settings);
            m_Cover = new ShadowCover(settings);
        }

        /// <summary>Каким было последнее выбранное место (для журнала).</summary>
        public string LastPickKind { get; private set; } = "";

        /// <summary>Бот сейчас рядом с игроком (по последнему замеру пути).</summary>
        public bool IsNear { get; private set; }

        /// <summary>Длина пути до игрока по последнему замеру, м; пути нет - бесконечность.</summary>
        public float PathToPlayer { get; private set; } = float.MaxValue;

        /// <summary>Бот накопил время на отлучку или ещё идёт отлучка после загрузки.</summary>
        public bool CanBeAway => IsStartAway || m_Share.CanBeAway;

        /// <summary>Идёт отлучка после загрузки (Start Away Seconds): бот ещё не видел и не слышал игрока.</summary>
        public bool IsStartAway => m_StartAwayLeft > 0f;

        /// <summary>Доля времени рядом с игроком с начала (для отладки).</summary>
        public float NearShareSoFar => m_TotalTime > 0f ? m_NearTime / m_TotalTime : 0f;

        public void Tick(NavMeshAgent agent, Vector3 self, Transform player, float deltaTime)
        {
            if (player == null)
            {
                return;
            }

            m_CheckTimer -= deltaTime;

            if (m_CheckTimer <= 0f)
            {
                m_CheckTimer = m_Settings.CheckInterval;
                PathToPlayer = m_Meter.TryMeasure(agent, self, player.position, out float length) ? length : float.MaxValue;
                IsNear = PathToPlayer <= m_Settings.NearDistance;
            }

            // Отлучка после загрузки: доля начинает считаться, когда она кончилась.
            if (IsStartAway)
            {
                m_StartAwayLeft -= deltaTime;
                return;
            }

            m_Share.Tick(IsNear, deltaTime);
            m_TotalTime += deltaTime;

            if (IsNear)
            {
                m_NearTime += deltaTime;
            }
        }

        /// <summary>
        /// Куда идти: накопил отлучку - не ближе Away Min Distance от игрока, иначе - рядом с ним. Из подходящих мест - первое
        /// укрытое (ShadowCover), нет такого - лучшее; в открытый заход - первое подходящее.
        /// </summary>
        public bool TryPick(NpcBlackboard blackboard, out Vector3 place, out bool isAway)
        {
            var agent = blackboard.Agent;
            var self = blackboard.Self.position;
            var player = blackboard.PlayerTransform;
            isAway = player == null || CanBeAway;
            place = self;

            if (!NpcNavigation.IsReady(agent))
            {
                return false;
            }

            // Новый заход к игроку после отлучки: решается один раз, открытый он или нет.
            if (!isAway && m_WasAway)
            {
                m_IsOpenApproach = Random.value < m_Settings.OpenApproachChance;
            }

            m_WasAway = isAway;
            bool isOpen = !isAway && m_IsOpenApproach;
            bool usesCover = player != null && !isOpen && m_Settings.RouteClearance > 0f;
            bool hasBest = false;
            float bestScore = float.MinValue;
            var best = self;

            // Отлучка после загрузки: первое место с дорогой не ближе Away Min Distance по пути и не на виду у игрока.
            if (player != null && IsStartAway)
            {
                for (int i = 0; i < m_Settings.PickAttempts; i++)
                {
                    var candidate = Around(self, m_Settings.AwayRadius.x, m_Settings.AwayRadius.y);

                    if (NpcNavigation.TryGetReachable(agent, candidate, SampleDistance, null, out var point)
                        && Fits(agent, point, player.position, true)
                        && m_Cover.IsRouteHidden(blackboard, self, point, m_Settings.AwayMinDistance, m_Settings.StartAwayClearance))
                    {
                        place = point;
                        LastPickKind = $"отлучка после загрузки: дорога не ближе {m_Settings.AwayMinDistance:0} м по пути, " +
                                       $"{m_Settings.StartAwayClearance:0.#} м по прямой и не на виду";
                        return true;
                    }
                }

                LastPickKind = "отлучка после загрузки: места с такой дорогой нет";
                return false;
            }

            for (int i = 0; i < m_Settings.PickAttempts; i++)
            {
                var candidate = isAway ? Around(self, m_Settings.AwayRadius.x, m_Settings.AwayRadius.y)
                    : Around(player.position, m_Settings.NearMinDistance, m_Settings.NearDistance);

                if (!NpcNavigation.TryGetReachable(agent, candidate, SampleDistance, null, out var point))
                {
                    continue;
                }

                if (player != null && !Fits(agent, point, player.position, isAway))
                {
                    continue;
                }

                if (!usesCover)
                {
                    place = point;
                    m_IsOpenApproach = false;
                    LastPickKind = isOpen ? "открытый заход, может пройти мимо игрока" : "";
                    return true;
                }

                if (!m_Cover.TryRate(blackboard, self, point, out float score, out bool isCovered))
                {
                    continue;
                }

                if (isCovered)
                {
                    place = point;
                    LastPickKind = "соседний коридор";
                    return true;
                }

                if (!hasBest || score > bestScore)
                {
                    hasBest = true;
                    bestScore = score;
                    best = point;
                }
            }

            if (!hasBest)
            {
                return false;
            }

            place = best;
            LastPickKind = "укрытого места нет - лучшее из найденных";
            return true;
        }

        /// <summary>Увидел или услышал игрока: отлучка после загрузки кончилась, дальше как обычно.</summary>
        public void EndStartAway()
        {
            m_StartAwayLeft = 0f;
        }

        /// <summary>
        /// Отлучка после загрузки: оставшаяся дорога от бота до места (или само место, где бот стоит) всё ещё не ближе Away Min
        /// Distance к игроку по пути, Start Away Clearance по прямой и не на виду (игрок мог подойти или его поставили на место
        /// после выбора).
        /// </summary>
        public bool IsStartRouteStillHidden(NpcBlackboard blackboard, Vector3 place)
        {
            return blackboard.PlayerTransform == null
                   || m_Cover.IsRouteHidden(blackboard, blackboard.Self.position, place, m_Settings.AwayMinDistance,
                       m_Settings.StartAwayClearance);
        }

        /// <summary>Место всё ещё годится: рядом - игрок от него не дальше Near Distance, вдали - отлучка не кончилась.</summary>
        public bool IsStillGood(NavMeshAgent agent, Vector3 place, Transform player, bool isAway)
        {
            if (player == null)
            {
                return true;
            }

            if (isAway != CanBeAway)
            {
                return false;
            }

            return isAway || (m_Meter.TryMeasure(agent, place, player.position, out float length) && length <= m_Settings.NearDistance);
        }

        private bool Fits(NavMeshAgent agent, Vector3 point, Vector3 player, bool isAway)
        {
            if (!m_Meter.TryMeasure(agent, point, player, out float length))
            {
                return isAway;
            }

            return isAway ? length > m_Settings.NearDistance && length >= m_Settings.AwayMinDistance
                : length <= m_Settings.NearDistance && length >= m_Settings.NearMinDistance;
        }

        private static Vector3 Around(Vector3 center, float min, float max)
        {
            var direction = Random.insideUnitCircle.normalized;
            float distance = Random.Range(Mathf.Min(min, max), Mathf.Max(min, max));
            return center + new Vector3(direction.x, 0f, direction.y) * distance;
        }
    }
}
