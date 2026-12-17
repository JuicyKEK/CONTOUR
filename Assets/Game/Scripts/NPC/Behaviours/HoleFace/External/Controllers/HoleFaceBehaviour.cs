using System;
using Game.Scripts.NPC.Behaviours.Common;
using Game.Scripts.NPC.Behaviours.Common.Controllers;
using Game.Scripts.NPC.Runtime.Core;
using Game.Scripts.NPC.Runtime.States;
using Game.Scripts.Player.Runtime.Interfaces;
using Game.Scripts.ShopMiniGame.Data;
using JuicyDI;
using JuicyDI.Attributes;
using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.HoleFace.Controllers
{
    /// <summary>
    /// Поведение HoleFace в магазине (слова владельца): ходит по залу и проверяет, выбирает ли игрок букет - смотрит ли на
    /// букет (прицел, не окно подбора).
    ///  1. Увидел игрока, который не смотрит на букет, - останавливается и даёт ему Notice Seconds навестись на букет;
    ///     навёлся - расслабляется и идёт дальше.
    ///  2. Не навёлся - напряжённо идёт к игроку; навёлся за Approach Seconds - бот подходит и осматривает его
    ///     Inspect Seconds, потом разворачивается и идёт дальше.
    ///  3. Не навёлся ни за первое, ни за второе время или отвёл взгляд от букета после него - погоня, чтобы убить.
    ///     Теряет игрока, только если не видел его Lose After Seconds.
    ///  4. Игрок ушёл из виду до конца первого или второго времени (или погоня его потеряла) - бот бежит туда, где видел
    ///     его последним; там видит - всё сначала; не видит - осматривается Look Around Seconds, потом Search Seconds
    ///     тщательно обходит небольшую область вокруг (поиск), потом - обычный обход.
    /// Тип бота - агрессия "Ручное переключение", не агрессивный на старте: агрессия включается погоней и снимается, когда
    /// бот потерял игрока. Команды режиссёра магазина: Activate, Freeze, Resume, Vanish, LeaveOutOfSight.
    /// </summary>
    [JDIMonoController]
    public class HoleFaceBehaviour : NpcBehaviourModule, IUpdateSequence
    {
        [Header("Проверка: игрок смотрит на букет")]
        [Tooltip("Букеты, на которые должен смотреть игрок (каталог букетов мини-игры).")]
        [SerializeField] private BouquetCatalogSO m_Bouquets;

        [Header("1. Заметил игрока")]
        [Tooltip("Сколько секунд бот стоит и ждёт, наведётся ли игрок на букет.")]
        [SerializeField, Min(0f)] private float m_NoticeSeconds = 1.5f;
        [Tooltip("Ключ анимации/звука: остановился, смотрит на игрока.")]
        [SerializeField] private string m_NoticeKey = "Notice";

        [Header("2. Идёт к игроку")]
        [Tooltip("Сколько секунд от начала подхода у игрока, чтобы навестись на букет.")]
        [SerializeField, Min(0f)] private float m_ApproachSeconds = 1.5f;
        [Tooltip("На каком расстоянии от игрока (м) бот останавливается и осматривает его.")]
        [SerializeField, Min(0f)] private float m_InspectDistance = 1.5f;
        [Tooltip("Ключ анимации/звука: напряжённо идёт к игроку (скорость - поиска из типа бота).")]
        [SerializeField] private string m_ApproachKey = "Approach";

        [Header("Осматривает игрока")]
        [Tooltip("Сколько секунд осматривает игрока, прежде чем уйти.")]
        [SerializeField, Min(0f)] private float m_InspectSeconds = 7f;
        [Tooltip("Ключ анимации/звука осмотра.")]
        [SerializeField] private string m_InspectKey = "Inspect";

        [Header("3. Погоня")]
        [Tooltip("Погоня теряет игрока, если не видела его столько секунд подряд.")]
        [SerializeField, Min(0f)] private float m_LoseAfterSeconds = 30f;

        [Header("4. Потерял игрока")]
        [Tooltip("Сколько секунд осматривается там, где видел игрока последним.")]
        [SerializeField, Min(0f)] private float m_LookAroundSeconds = 5f;
        [Tooltip("На сколько градусов поворачивается влево и вправо, осматриваясь.")]
        [SerializeField, Range(0f, 180f)] private float m_LookAroundAngle = 60f;
        [Tooltip("За сколько секунд поворачивается влево, вправо и обратно.")]
        [SerializeField, Min(0.5f)] private float m_LookAroundPeriod = 5f;
        [Tooltip("Ключ анимации/звука, с которым он стоит, осматриваясь.")]
        [SerializeField] private string m_LookAroundKey = "Idle";
        [Tooltip("Сколько секунд тщательно обходит небольшую область вокруг этого места (поиск, радиус - из типа бота), " +
                 "потом - обычный обход.")]
        [SerializeField, Min(0f)] private float m_SearchSeconds = 20f;

        [Header("Уход за угол (игрок выиграл)")]
        [Tooltip("В каком радиусе (м) бот ищет место, которого игрок не видит, чтобы уйти туда.")]
        [SerializeField, Min(1f)] private float m_LeaveRadius = 12f;

        [Inject] private IPlayerItemGaze m_Gaze;

        // Сколько раз пробовать случайную точку, чтобы уйти за угол.
        private const int LeavePointAttempts = 16;
        private const string LeavePointKey = "HoleFace/Leave";

        private PlayerSightCheck m_PlayerSight;
        private bool m_IsLeaving;

        /// <summary>Бот уходит за угол и исчезнет, как только игрок перестанет его видеть.</summary>
        public bool IsLeaving => m_IsLeaving;

        protected override void RegisterOwnStates(NpcStateMachine stateMachine, NpcBlackboard blackboard)
        {
            if (m_Gaze == null)
            {
                Debug.LogWarning($"[NPC] '{name}': в сцене нет взгляда игрока (IPlayerItemGaze, PlayerItemGazeController) - " +
                                 "HoleFace считает, что игрок на букеты не смотрит.", this);
            }

            if (m_Bouquets == null)
            {
                Debug.LogWarning($"[NPC] '{name}': у HoleFace не задан каталог букетов - игрок для него на букеты не смотрит.", this);
            }

            var check = new PlayerLooksAtItemCheck(m_Gaze, m_Bouquets);
            stateMachine.Register(new HoleFacePatrolState(check));
            stateMachine.Register(new NpcNoticeState(check, m_NoticeSeconds, m_NoticeKey));
            stateMachine.Register(new NpcApproachState(check, m_ApproachSeconds, m_InspectDistance, NpcPace.Search, m_ApproachKey));
            stateMachine.Register(new NpcInspectState(check, m_InspectSeconds, m_InspectKey));
            stateMachine.Register(new NpcGoToLastSeenState(check, NpcPace.Chase, m_LookAroundSeconds, m_LookAroundAngle,
                m_LookAroundPeriod, m_LookAroundKey, NpcStateId.Search));
            stateMachine.Register(new NpcAlertPerformState(check, m_LookAroundKey));
            stateMachine.Register(new HoleFaceSearchState(check, m_SearchSeconds, m_LoseAfterSeconds));

            float height = blackboard.Agent != null ? blackboard.Agent.height : 1.8f;
            m_PlayerSight = new PlayerSightCheck(transform, height, () => Blackboard?.PlayerTransform);
        }

        /// <summary>Мини-игра началась: бот оживает и спокойно обходит зал.</summary>
        public void Activate()
        {
            m_IsLeaving = false;

            if (!gameObject.activeSelf)
            {
                gameObject.SetActive(true);
            }

            if (!IsReady(nameof(Activate)))
            {
                return;
            }

            Npc.SetAggressive(false);
            Npc.ForcePatrol();
        }

        /// <summary>Нагнетание: бот замирает, где стоит, и на игрока не реагирует.</summary>
        public void Freeze()
        {
            if (!IsReady(nameof(Freeze)))
            {
                return;
            }

            m_IsLeaving = false;
            Npc.SetAggressive(false);
            Npc.ForceIdle();
        }

        /// <summary>Снова ходит по залу, спокойно (обход - с ближайшей точки).</summary>
        public void Resume()
        {
            if (!IsReady(nameof(Resume)))
            {
                return;
            }

            Npc.SetAggressive(false);
            Npc.LoseInterest();
        }

        /// <summary>Исчезает сразу (погас свет - игрок проиграл).</summary>
        public void Vanish()
        {
            m_IsLeaving = false;
            Npc.Despawn();
        }

        /// <summary>
        /// Уходит за угол и исчезает (игрок выиграл): идёт к ближайшему месту за укрытием (стена, шкаф между ним и игроком)
        /// и исчезает, как только игрок перестал его видеть. Игрок его уже не видит - исчезает сразу.
        /// </summary>
        public void LeaveOutOfSight()
        {
            if (!IsReady(nameof(LeaveOutOfSight)))
            {
                return;
            }

            Npc.SetAggressive(false);

            if (!m_PlayerSight.IsMet)
            {
                Vanish();
                return;
            }

            m_IsLeaving = true;

            // Укрытия рядом нет - уходит подальше от игрока; на игрока по пути не реагирует (идёт по команде, MoveTo) и
            // исчезает, когда игрок отвернётся.
            if (TryFindLeavePoint(out var point))
            {
                Npc.MoveTo(point, null, NpcPace.Calm, LeavePointKey);
                return;
            }

            Npc.ForceIdle();
        }

        public void CustomUpdate()
        {
            if (m_IsLeaving && isActiveAndEnabled && !m_PlayerSight.IsMet)
            {
                Npc.LogDebug("ушёл из виду - исчез");
                Vanish();
            }
        }

        private bool IsReady(string command)
        {
            if (Npc.IsInitialized)
            {
                return true;
            }

            Debug.LogWarning($"[NPC] '{name}': HoleFace ещё не запущен - команда '{command}' не выполнена.", this);
            return false;
        }

        // Куда уйти: ближайшая к боту из случайных точек NavMesh вокруг него, загороженная от глаз игрока (стеной, шкафом), -
        // не ближе к игроку, чем бот сейчас (уходит, а не обходит игрока за спину); таких нет - самая далёкая от игрока.
        private bool TryFindLeavePoint(out Vector3 point)
        {
            point = transform.position;
            float height = Npc.Agent != null ? Npc.Agent.height : 1.8f;
            var player = Blackboard?.PlayerTransform;
            var from = player != null ? player.position : transform.position;
            float botAway = (transform.position - from).sqrMagnitude;
            Func<Vector3, bool> isNotTowardPlayer = candidate => (candidate - from).sqrMagnitude >= botAway;
            float nearestCovered = float.MaxValue;
            float farthestOpen = -1f;
            bool isCovered = false;
            bool isFound = false;

            for (int i = 0; i < LeavePointAttempts; i++)
            {
                if (!NpcNavigation.TryGetRandomReachablePoint(Npc.Agent, transform.position, m_LeaveRadius, 1f, isNotTowardPlayer,
                        out var candidate))
                {
                    continue;
                }

                if (PlayerSightCheck.IsHiddenFromPlayer(candidate + Vector3.up * height, transform, player)
                    && PlayerSightCheck.IsHiddenFromPlayer(candidate + Vector3.up * (height * 0.6f), transform, player))
                {
                    float distance = (candidate - transform.position).sqrMagnitude;

                    if (distance < nearestCovered)
                    {
                        nearestCovered = distance;
                        point = candidate;
                        isCovered = true;
                        isFound = true;
                    }

                    continue;
                }

                float away = (candidate - from).sqrMagnitude;

                if (!isCovered && away > farthestOpen)
                {
                    farthestOpen = away;
                    point = candidate;
                    isFound = true;
                }
            }

            return isFound;
        }
    }
}
