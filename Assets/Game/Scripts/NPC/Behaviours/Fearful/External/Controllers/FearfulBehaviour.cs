using System.Collections.Generic;
using Game.Scripts.Contracts;
using Game.Scripts.NPC.Behaviours.Common.Controllers;
using Game.Scripts.NPC.Runtime.Core;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.Fearful.Controllers
{
    /// <summary>
    /// Двойняшки у спуска ждут взгляда игрока. При погоне ищут обход. Закрывают головы, только когда один выход из
    /// комнаты перегорожен креслом-каталкой (IPassageBlocker), а другой держит игрок. Подбор ключа доступен только после
    /// посадки (NpcTearApartBehaviour).
    /// </summary>
    [JDIMonoController]
    public class FearfulBehaviour : NpcBehaviourModule, IUpdateSequence, INpcTearTarget, INpcDeathState
    {
        [Inject(IsOptional = true)] private IPassageBlocker m_PassageBlocker;

        [Header("Углы")]
        [Tooltip("Угол, из-за которого он выглядывает на старте.")]
        [SerializeField] private NpcCornerPoint m_StartCorner;
        [Tooltip("Все углы, где он выглядывает или забивается (NpcCornerPoint на сцене).")]
        [SerializeField] private NpcCornerPoint[] m_Corners = new NpcCornerPoint[0];

        [Tooltip("Промежуточная точка первого побега в X/Z родителя Start Corner. Используется, если задан First Hideout.")]
        [SerializeField] private Vector2 m_FirstVia;
        [SerializeField] private NpcCornerPoint m_FirstHideout;

        [Tooltip("Области, где побег возможен только через выход наружу. Координаты относительно родителя Start Corner.")]
        [SerializeField] private FearfulEscapeArea[] m_EscapeAreas = new FearfulEscapeArea[0];

        [Header("Головы")]
        [Tooltip("Кости голов: игрок замечает его, когда видит хоть одну; отсюда же смотрит он. Пусто - точка на высоте " +
                 "агента.")]
        [SerializeField] private Transform[] m_Heads = new Transform[0];

        [Header("Игрок заметил / преследует")]
        [Tooltip("Дальше этого (м) игрок его не замечает и он игрока не видит.")]
        [SerializeField, Min(0f)] private float m_NoticeDistance = 15f;
        [Tooltip("Сколько секунд подряд игрок должен видеть его головы, чтобы заметить.")]
        [SerializeField, Min(0f)] private float m_NoticeSeconds = 0.3f;
        [Tooltip("Радиус преследования при прямой видимости. За стеной таймер продолжает идти.")]
        [SerializeField, Min(0f)] private float m_ChaseDistance = 8f;
        [Tooltip("После первого испуга близость без преград тоже спугивает двойняшек (м).")]
        [SerializeField, Min(0f)] private float m_ScareDistance = 1.5f;
        [Tooltip("Секунды без преследования до поиска ближайшего к игроку угла с обзором.")]
        [SerializeField, Min(0f)] private float m_RelocateSeconds = 60f;

        [Header("Бегство")]
        [Tooltip("Скорость бегства, м/с - быстрее игрока (бег игрока - 5 м/с). Бег в аниматоре подстраивается под неё " +
                 "(профиль анимаций, Run Clip Speed).")]
        [SerializeField, Min(0f)] private float m_FleeSpeed = 5.5f;
        [Tooltip("Предпочтительная дистанция от игрока на открытых участках маршрута (м).")]
        [SerializeField, Min(0f)] private float m_PassRadius = 2.5f;
        [Tooltip("Минимальный зазор при обходе, если безопаснее не пройти (м).")]
        [SerializeField, Min(0.5f)] private float m_MinPassRadius = 1.3f;
        [Tooltip("Выходы не перегорожены креслом-каталкой, а путь загородил игрок: двойняшки проскакивают мимо него, если " +
                 "от середины до середины не меньше этого (м). Их тела соприкасаются на 0,6.")]
        [SerializeField, Min(0.6f)] private float m_SlipRadius = 0.75f;
        [Tooltip("Один выход из комнаты перегорожен креслом-каталкой: мимо игрока к другому двойняшки не бегут, если путь проходит " +
                 "ближе этого (м) и между ними нет стены. Меньше - легче проскочить, поймать труднее.")]
        [SerializeField, Min(0.6f)] private float m_HoldRadius = 3.5f;
        [Tooltip("Кресло-каталка в широком проёме: мимо неё двойняшки не бегут, если до края проёма не больше этого (м).")]
        [SerializeField, Min(0f)] private float m_BlockerGap = 3.2f;
        [Tooltip("Промежуточные точки обхода в локальных X/Z родителя Start Corner. Проверяются по NavMesh.")]
        [SerializeField] private Vector2[] m_Bypasses =
        {
            // Южный проход палаты, обход за стеной W3–W4 и северный проход.
            new(-2.2f, 25f), new(-3.3f, 31f), new(-2.2f, 36f),
            // Холл E3, северный зал и дальний край его широкого выхода.
            new(2.2f, 26.4f), new(2.3f, 30f), new(1.4f, 31.25f),
            // Противоположная сторона петли, по коридору.
            new(0f, 30.5f)
        };
        [Tooltip("Насколько (м) место, куда он бежит, должно быть дальше от игрока, чем он сейчас.")]
        [SerializeField, Min(0f)] private float m_EscapeMargin = 1f;

        [Tooltip("Сколько места нужно телу в обе стороны от середины (м). Путь держится от стен не ближе, а в проёмах уже - идёт " +
                 "по середине. Больше - дальше от стен. 0 - вплотную, как проложил NavMesh.")]
        [SerializeField, Min(0f)] private float m_BodyHalfWidth = 0.5f;

        [Header("Крадётся")]
        [Tooltip("Сколько метров до угла он крадётся (до этого бежит).")]
        [SerializeField, Min(0f)] private float m_SneakDistance = 3f;
        [Tooltip("Скорость, когда крадётся, м/с: скорость клипа Sneak_Walk × масштаб модели - иначе ноги скользят.")]
        [SerializeField, Min(0f)] private float m_SneakSpeed = 0.33f;
        [Tooltip("Ключ анимации/звука: начал красться.")]
        [SerializeField] private string m_SneakKey = "Sneak";

        [Header("Выглядывает")]
        [Tooltip("Ключ анимации/звука: выглядывает из-за угла.")]
        [SerializeField] private string m_PeekKey = "Peek";

        [Header("Забивается в угол")]
        [Tooltip("Сколько секунд подряд монстр должен видеть игрока при перекрытых выходах.")]
        [SerializeField, Min(0.2f)] private float m_ConfirmSeconds = 0.35f;
        [Tooltip("В каком радиусе по пути (м) он ищет угол, где забиться. Нет такого - садится, где стоит.")]
        [SerializeField, Min(0f)] private float m_CowerSearchDistance = 6f;
        [Tooltip("Ключ анимации/звука: сел в угол и трясётся.")]
        [SerializeField] private string m_CowerKey = "Cower";

        [Header("Тело")]
        [Tooltip("Аниматор монстра - тело после разрыва (и после загрузки) стоит в последнем кадре разрыва. Пусто - " +
                 "ищется в детях.")]
        [SerializeField] private Animator m_Animator;
        [Tooltip("Состояние аниматора - разрыв; тело после загрузки - в его последнем кадре.")]
        [SerializeField] private string m_DeadAnimatorState = "Tear_Death";

        private readonly ReactiveProperty<bool> m_CanBeTorn = new(false);
        private readonly ReactiveProperty<bool> m_IsDead = new(false);
        private FearfulContext m_Context;
        private readonly Quaternion[] m_HeadPose = new Quaternion[2];
        private bool m_LookingAround;
        private FearfulSenses m_Senses;
        private bool m_HasDeadPose;
        private Vector3 m_DeadPosition;
        private Quaternion m_DeadRotation;

        public ReadOnlyReactiveProperty<bool> CanBeTorn => m_CanBeTorn;
        public ReadOnlyReactiveProperty<bool> IsDead => m_IsDead;

        /// <summary>Что он знает об игроке (для отладки).</summary>
        public FearfulSenses Senses => m_Senses;

        protected override void RegisterOwnStates(NpcStateMachine stateMachine, NpcBlackboard blackboard)
        {
            float height = blackboard.Agent != null ? blackboard.Agent.height : 1.8f;
            var check = new PlayerSeesPointsCheck(transform, m_Heads, height, () => Blackboard?.PlayerTransform);
            m_Senses = new FearfulSenses(check, transform, m_Heads, height, () => Blackboard?.PlayerTransform,
                m_NoticeDistance, m_NoticeSeconds, m_ChaseDistance);

            var settings = new FearfulSettings
            {
                ScareDistance = m_ScareDistance,
                NoticeDistance = m_NoticeDistance,
                ConfirmSeconds = m_ConfirmSeconds,
                MinPassRadius = Mathf.Min(m_PassRadius, m_MinPassRadius),
                SlipRadius = Mathf.Min(m_SlipRadius, m_MinPassRadius),
                HoldRadius = m_HoldRadius,
                BlockerGap = m_BlockerGap,
                Bypasses = m_Bypasses,
                FirstVia = m_FirstVia,
                EscapeAreas = m_EscapeAreas,
                FirstHideout = m_FirstHideout,
                RouteSpace = m_StartCorner != null ? m_StartCorner.transform.parent : null,
                RelocateSeconds = m_RelocateSeconds,
                FleeSpeed = m_FleeSpeed,
                SneakSpeed = m_SneakSpeed,
                SneakDistance = m_SneakDistance,
                PassRadius = m_PassRadius,
                EscapeMargin = m_EscapeMargin,
                BodyHalfWidth = m_BodyHalfWidth,
                CowerSearchDistance = m_CowerSearchDistance,
                PeekKey = m_PeekKey,
                SneakKey = m_SneakKey,
                CowerKey = m_CowerKey
            };

            var passages = new EscapePassages(settings, () => m_PassageBlocker);
            m_Context = new FearfulContext(m_Senses, CollectCorners(), settings, passages)
            {
                CurrentCorner = m_StartCorner,
                IsTorn = m_IsDead.Value
            };

            if (m_StartCorner == null)
            {
                Debug.LogWarning($"[NPC] '{name}': у пугливого монстра не задан начальный угол (Start Corner) - он выглядывает, " +
                                 "где стоит.", this);
            }

            stateMachine.Register(new FearfulPeekState(m_Context));
            stateMachine.Register(new FearfulFleeState(m_Context));
            stateMachine.Register(new FearfulSneakState(m_Context));
            stateMachine.Register(new FearfulCowerState(m_Context));
        }

        public void CustomUpdate()
        {
            RestoreHeads();
            if (m_Context == null || !isActiveAndEnabled)
            {
                return;
            }

            if (m_HasDeadPose && Npc.IsInitialized)
            {
                m_HasDeadPose = false;
                ApplyDeadPose();
            }

            if (m_IsDead.Value || m_Context.IsTorn)
            {
                return;
            }

            m_Senses.Tick(Time.deltaTime);
            m_Context.Passages.Refresh();
            m_CanBeTorn.Value = Npc.CurrentState == NpcStateId.Cower && m_Context.IsSeated;
        }

        // До посадки одна голова следит за игроком, вторая ищет выход.
        // Повороты накладываем поверх анимации только на время заминки.
        private void LateUpdate()
        {
            if (m_Context == null || m_Context.IsTorn || m_Context.Hesitation <= 0f ||
                Blackboard?.PlayerTransform == null || m_Heads == null || m_Heads.Length < 2 ||
                m_Heads[0] == null || m_Heads[1] == null || m_LookingAround)
            {
                return;
            }

            float t = m_Context.Hesitation;
            float weight = Mathf.Sin(t * Mathf.PI);
            var toward = Blackboard.PlayerTransform.position - transform.position;
            toward.y = 0f;
            float turn = Vector3.SignedAngle(transform.forward, toward, Vector3.up);
            m_HeadPose[0] = m_Heads[0].localRotation;
            m_HeadPose[1] = m_Heads[1].localRotation;
            m_Heads[0].Rotate(Vector3.up, Mathf.Clamp(turn, -25f, 25f) * weight, Space.World);
            m_Heads[1].Rotate(Vector3.up, Mathf.Sin(t * 2f * Mathf.PI) * 32f * weight, Space.World);
            m_LookingAround = true;
        }

        private void OnDisable() => RestoreHeads();

        private void RestoreHeads()
        {
            if (!m_LookingAround)
            {
                return;
            }

            m_LookingAround = false;
            for (int i = 0; i < m_HeadPose.Length; i++)
            {
                if (m_Heads[i] != null)
                {
                    m_Heads[i].localRotation = m_HeadPose[i];
                }
            }
        }

        public void BeginTear()
        {
            if (m_Context != null)
            {
                m_Context.IsTorn = true;
            }

            m_CanBeTorn.Value = false;
            NpcNavigation.Halt(Npc.Agent);
            Npc.LogDebug("игрок её разрывает");
        }

        public void FinishTear()
        {
            m_IsDead.Value = true;
            MakeBody();
            Npc.LogDebug("мертва, тело остаётся");
        }

        public void RestoreDead(Vector3 localPosition, Quaternion localRotation)
        {
            m_IsDead.Value = true;
            m_CanBeTorn.Value = false;
            m_DeadPosition = localPosition;
            m_DeadRotation = localRotation;
            m_HasDeadPose = true;

            if (m_Context != null)
            {
                m_Context.IsTorn = true;
            }
        }

        // Сохранённое тело: на месте, в последнем кадре разрыва (бот уже запущен - иначе его старт поставил бы его обратно).
        private void ApplyDeadPose()
        {
            m_Context.IsTorn = true;
            MakeBody();
            transform.SetLocalPositionAndRotation(m_DeadPosition, m_DeadRotation);

            var animator = m_Animator != null ? m_Animator : GetComponentInChildren<Animator>();

            if (animator != null && !string.IsNullOrEmpty(m_DeadAnimatorState))
            {
                animator.Play(m_DeadAnimatorState, 0, 1f);
            }
        }

        // Мёртв: бот (FSM, восприятие, аниматор бота) и агент выключены, тело стоит, где сидело.
        private void MakeBody()
        {
            m_CanBeTorn.Value = false;

            if (Npc.Agent != null)
            {
                Npc.Agent.enabled = false;
            }

            Npc.enabled = false;
        }

        private List<INpcCorner> CollectCorners()
        {
            var corners = new List<INpcCorner>();

            if (m_StartCorner != null)
            {
                corners.Add(m_StartCorner);
            }

            foreach (var corner in m_Corners)
            {
                if (corner != null && !corners.Contains(corner))
                {
                    corners.Add(corner);
                }
            }

            return corners;
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            m_CanBeTorn.Dispose();
            m_IsDead.Dispose();
        }
    }
}
