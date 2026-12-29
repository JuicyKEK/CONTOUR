using Game.Scripts.NPC.Runtime.Core;
using Game.Scripts.NPC.Runtime.Data;
using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.Flesh
{
    /// <summary>
    /// Захват через низкое укрытие. Игрок стоит там, куда туша не встаёт (щель между высокой и низкой частью островка), - бот
    /// бежит не к ближайшей точке своего NavMesh (она бывает за высокой частью), а к месту на полу, откуда до игрока можно
    /// дотянуться: не дальше Reach Over Distance, и линия на высоте Reach Height ничем не закрыта (низкая часть ниже неё,
    /// высокая часть и стены выше). Видит игрока, стоит не дальше Reach Over Distance, ближе встать негде и линия свободна -
    /// хватает: погоня отдаёт атаку, FleshAttackState засчитывает захват с этого расстояния.
    /// Игрок на открытом полу или есть место не дальше Catch Distance, откуда линия свободна, - захват штатный, с Catch
    /// Distance. Не видит игрока (присел за укрытием) - погоня сюда не обращается, захвата нет.
    /// </summary>
    public sealed class FleshReach
    {
        // Места пересчитываются раз в RefreshSeconds, а если игрок сдвинулся на RefreshShift - не чаще раза в MinRefreshSeconds.
        private const float RefreshSeconds = 0.3f;
        private const float MinRefreshSeconds = 0.1f;
        private const float RefreshShift = 0.4f;
        // Ближайшее место бота не дальше этого от игрока и линия свободна - игрок на открытом полу.
        private const float OpenFloorGap = 0.75f;
        // Место для захвата - на полу у ног игрока, не на крышке стола или стеллажа.
        private const float FloorTolerance = 0.5f;
        // В каком радиусе от точки кольца искать NavMesh бота.
        private const float SpotSnap = 0.4f;
        // Запас к расстояниям захвата.
        private const float Margin = 0.1f;
        // Кольца вокруг игрока: от FirstRing через RingStep до Reach Over Distance.
        private const float FirstRing = 1.0f;
        private const float RingStep = 0.4f;
        private const int Directions = 16;
        // Сколько ближайших к боту мест проверить замером пути.
        private const int PathChecks = 4;
        // Как у штатной атаки: игрок выше или ниже бота больше чем на столько - не хватает.
        private const float VerticalTolerance = 1.5f;
        private const float HeadBelowTop = 0.15f;
        private const float DefaultPlayerHeight = 1.7f;
        private static readonly RaycastHit[] s_Hits = new RaycastHit[16];

        private readonly FleshArena m_Arena;
        private readonly Transform m_Self;
        private readonly NpcTypeDefinitionSO m_Definition;
        private readonly float m_ReachHeight;
        private readonly float[] m_Rings;
        private readonly Vector3[] m_Spots;
        private readonly float[] m_Costs;
        private readonly bool[] m_IsClose;
        private readonly bool[] m_IsTried;
        private int m_SpotCount;
        private float m_SinceRefresh;
        private Vector3 m_RefreshedFor;
        private bool m_HasSpot;
        private Vector3 m_Spot;
        private bool m_IsOutOfReach;
        private Transform m_CachedPlayer;
        private CharacterController m_PlayerBody;

        public FleshReach(FleshArena arena, Transform self, NpcTypeDefinitionSO definition, FleshHuntSettingsSO settings)
        {
            m_Arena = arena;
            m_Self = self;
            m_Definition = definition;
            m_ReachHeight = settings.ReachHeight;
            ReachOverDistance = Mathf.Max(settings.ReachOverDistance, definition.CatchDistance);

            float farthest = Mathf.Max(FirstRing, ReachOverDistance - Margin);
            int rings = Mathf.CeilToInt((farthest - FirstRing) / RingStep) + 1;
            m_Rings = new float[rings];

            for (int i = 0; i < rings; i++)
            {
                m_Rings[i] = Mathf.Min(FirstRing + RingStep * i, farthest);
            }

            m_Spots = new Vector3[rings * Directions];
            m_Costs = new float[m_Spots.Length];
            m_IsClose = new bool[m_Spots.Length];
            m_IsTried = new bool[m_Spots.Length];
        }

        /// <summary>С какого расстояния бот хватает через низкое укрытие.</summary>
        public float ReachOverDistance { get; }

        /// <summary>Погоня отдала атаку захватом через укрытие (FleshAttackState засчитывает её с Reach Over Distance).</summary>
        public bool IsGrabbingOver { get; private set; }

        /// <summary>Игрок там, куда бот не встаёт, и места в Catch Distance со свободной линией нет (для отладки).</summary>
        public bool IsPlayerOutOfReach => m_IsOutOfReach;

        /// <summary>Начало погони: места - заново.</summary>
        public void Reset()
        {
            m_SinceRefresh = float.MaxValue;
            m_HasSpot = false;
            m_IsOutOfReach = false;
            IsGrabbingOver = false;
        }

        /// <summary>
        /// Куда бежать к игроку, которого бот видит: ближайшее к нему место (nearestPlace) или, если игрок там, куда туша не
        /// встаёт, - место, откуда до него можно дотянуться.
        /// </summary>
        public Vector3 GetChaseTarget(NpcBlackboard blackboard, Vector3 nearestPlace, float deltaTime)
        {
            var player = blackboard.PlayerTransform;
            m_SinceRefresh += deltaTime;
            bool hasMoved = (player.position - m_RefreshedFor).sqrMagnitude > RefreshShift * RefreshShift;

            if (m_SinceRefresh >= RefreshSeconds || hasMoved && m_SinceRefresh >= MinRefreshSeconds)
            {
                Refresh(player, nearestPlace);
            }

            return m_HasSpot ? m_Spot : nearestPlace;
        }

        /// <summary>
        /// Хватает через укрытие: игрок там, куда не встать ближе Catch Distance, он дальше Catch Distance, но не дальше Reach
        /// Over Distance, на том же полу, и линия от бота до него свободна. Видит ли бот игрока, проверяет погоня.
        /// </summary>
        public bool CanGrabOver(NpcBlackboard blackboard)
        {
            var player = blackboard.PlayerTransform;

            if (!m_IsOutOfReach || player == null || blackboard.AttackCooldownTimer > 0f || blackboard.Controller.IsPlayerCaptured)
            {
                return false;
            }

            float distance = blackboard.DistanceToPlayer;

            if (distance <= m_Definition.CatchDistance || distance > ReachOverDistance)
            {
                return false;
            }

            if (Mathf.Abs(player.position.y - m_Self.position.y) > VerticalTolerance)
            {
                return false;
            }

            return IsLineClear(m_Self.position, player);
        }

        public void BeginGrabOver()
        {
            IsGrabbingOver = true;
        }

        public void EndGrabOver()
        {
            IsGrabbingOver = false;
        }

        private void Refresh(Transform player, Vector3 nearestPlace)
        {
            var feet = player.position;
            m_SinceRefresh = 0f;
            m_RefreshedFor = feet;
            m_HasSpot = false;
            m_IsOutOfReach = false;

            if (IsOnFloor(nearestPlace, feet) && Horizontal(nearestPlace, feet) <= OpenFloorGap && IsLineClear(nearestPlace, player))
            {
                return;
            }

            GatherSpots(player, feet, m_Definition.CatchDistance - Margin);

            if (TryPick(true))
            {
                return;
            }

            m_IsOutOfReach = true;
            TryPick(false);
        }

        // Места на полу вокруг игрока, откуда до него можно дотянуться.
        private void GatherSpots(Transform player, Vector3 feet, float closeRange)
        {
            m_SpotCount = 0;
            var self = m_Self.position;

            for (int ring = 0; ring < m_Rings.Length; ring++)
            {
                float radius = m_Rings[ring];
                float shift = (ring & 1) == 0 ? 0f : 0.5f;

                for (int i = 0; i < Directions; i++)
                {
                    float angle = (i + shift) * (Mathf.PI * 2f / Directions);
                    var point = feet + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;

                    if (!m_Arena.TrySamplePlace(point, SpotSnap, out var place) || !IsOnFloor(place, feet))
                    {
                        continue;
                    }

                    float gap = Horizontal(place, feet);

                    if (gap > ReachOverDistance - Margin || !IsLineClear(place, player))
                    {
                        continue;
                    }

                    m_Spots[m_SpotCount] = place;
                    m_Costs[m_SpotCount] = Horizontal(place, self);
                    m_IsClose[m_SpotCount] = gap <= closeRange;
                    m_IsTried[m_SpotCount] = false;
                    m_SpotCount++;
                }
            }
        }

        // Ближайшее к боту место нужного вида, до которого он дойдёт целым путём.
        private bool TryPick(bool close)
        {
            for (int check = 0; check < PathChecks; check++)
            {
                int best = -1;

                for (int i = 0; i < m_SpotCount; i++)
                {
                    if (m_IsClose[i] == close && !m_IsTried[i] && (best < 0 || m_Costs[i] < m_Costs[best]))
                    {
                        best = i;
                    }
                }

                if (best < 0)
                {
                    return false;
                }

                m_IsTried[best] = true;

                if (m_Arena.IsReachable(m_Spots[best]))
                {
                    m_Spot = m_Spots[best];
                    m_HasSpot = true;
                    return true;
                }
            }

            return false;
        }

        // Линия от места на высоте Reach Height до головы игрока: высокая часть островка или стена закрывают, низкая нет.
        private bool IsLineClear(Vector3 from, Transform player)
        {
            CachePlayer(player);
            float top = m_PlayerBody != null && m_PlayerBody.enabled
                ? m_PlayerBody.bounds.max.y
                : player.position.y + DefaultPlayerHeight;
            var start = new Vector3(from.x, from.y + m_ReachHeight, from.z);
            var end = new Vector3(player.position.x, Mathf.Min(start.y, top - HeadBelowTop), player.position.z);
            var toEnd = end - start;
            float length = toEnd.magnitude;

            if (length < 0.01f)
            {
                return true;
            }

            int mask = m_Definition.LineOfSightObstacles.value != 0 ? m_Definition.LineOfSightObstacles.value : Physics.DefaultRaycastLayers;
            int count = Physics.RaycastNonAlloc(start, toEnd / length, s_Hits, length, mask, QueryTriggerInteraction.Ignore);

            for (int i = 0; i < count; i++)
            {
                var hit = s_Hits[i].transform;

                if (!hit.IsChildOf(m_Self) && hit != player && !hit.IsChildOf(player))
                {
                    return false;
                }
            }

            return true;
        }

        private void CachePlayer(Transform player)
        {
            if (m_CachedPlayer != player)
            {
                m_CachedPlayer = player;
                m_PlayerBody = player.GetComponent<CharacterController>();
            }
        }

        private static bool IsOnFloor(Vector3 place, Vector3 feet)
        {
            return Mathf.Abs(place.y - feet.y) <= FloorTolerance;
        }

        private static float Horizontal(Vector3 a, Vector3 b)
        {
            float x = a.x - b.x;
            float z = a.z - b.z;
            return Mathf.Sqrt(x * x + z * z);
        }
    }
}
