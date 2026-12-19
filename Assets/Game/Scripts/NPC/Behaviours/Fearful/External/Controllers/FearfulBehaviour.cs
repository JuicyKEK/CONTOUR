using System.Collections.Generic;
using Game.Scripts.NPC.Behaviours.Common.Controllers;
using Game.Scripts.NPC.Runtime.Core;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.Fearful.Controllers
{
    /// <summary>
    /// Поведение пугливого монстра Medpunkt_10 на 3 этаже ЖК (слова владельца, OWNER_TASK.md, OWNER_ANSWERS_3.md):
    ///  1. Выглядывает из-за угла (Peek) - на старте из Start Corner, у спуска.
    ///  2. Игрок заметил его (видит головы Notice Seconds не дальше Notice Distance) или подошёл ближе Chase Distance -
    ///     бежит быстрее игрока (Flee Speed), не пробегая мимо игрока: к углу дальше от игрока или просто дальше от него; в
    ///     петлях - по кругу (Panic).
    ///  3. Игрок загнал его в угол комнаты, откуда нет выхода в обход игрока, и он видит игрока - садится в угол и трясётся
    ///     (Cower). Тогда игрок может его разорвать (NpcTearApartBehaviour) и достать ключ.
    ///  4. Игрок не преследует его (не видит и дальше Chase Distance) Relocate Seconds - он бежит, а последние Sneak
    ///     Distance метров крадётся к самому дальнему от игрока углу, откуда игрока видно прямой линией (Sneak), и
    ///     выглядывает оттуда.
    /// После разрыва мёртв: тело остаётся в углу (с последним кадром разрыва) и сохраняется (FearfulDeathStateSaver).
    /// Начальное состояние бота (NpcController, Initial State) - Peek.
    /// </summary>
    [JDIMonoController]
    public class FearfulBehaviour : NpcBehaviourModule, IUpdateSequence, INpcTearTarget, INpcDeathState
    {
        [Header("Углы")]
        [Tooltip("Угол, из-за которого он выглядывает на старте.")]
        [SerializeField] private NpcCornerPoint m_StartCorner;
        [Tooltip("Все углы, где он выглядывает или забивается (NpcCornerPoint на сцене).")]
        [SerializeField] private NpcCornerPoint[] m_Corners = new NpcCornerPoint[0];

        [Header("Головы")]
        [Tooltip("Кости голов: игрок замечает его, когда видит хоть одну; отсюда же смотрит он. Пусто - точка на высоте " +
                 "агента.")]
        [SerializeField] private Transform[] m_Heads = new Transform[0];

        [Header("Игрок заметил / преследует")]
        [Tooltip("Дальше этого (м) игрок его не замечает и он игрока не видит.")]
        [SerializeField, Min(0f)] private float m_NoticeDistance = 15f;
        [Tooltip("Сколько секунд подряд игрок должен видеть его головы, чтобы заметить.")]
        [SerializeField, Min(0f)] private float m_NoticeSeconds = 0.3f;
        [Tooltip("Игрок ближе этого (м, по полу, на том же этаже) - преследует, даже если не видит: пока преследует, " +
                 "к дальнему углу он не переходит. Убегает он, только когда игрок его заметил.")]
        [SerializeField, Min(0f)] private float m_ChaseDistance = 8f;
        [Tooltip("Сколько секунд игрок не должен его преследовать, чтобы он перешёл к самому дальнему от игрока углу, " +
                 "откуда игрока видно.")]
        [SerializeField, Min(0f)] private float m_RelocateSeconds = 60f;

        [Header("Бегство")]
        [Tooltip("Скорость бегства, м/с - быстрее игрока (бег игрока - 5 м/с). Бег в аниматоре подстраивается под неё " +
                 "(профиль анимаций, Run Clip Speed).")]
        [SerializeField, Min(0f)] private float m_FleeSpeed = 5.5f;
        [Tooltip("Путь бегства не должен проходить ближе этого (м) к игроку - иначе это бег через игрока.")]
        [SerializeField, Min(0f)] private float m_PassRadius = 2.5f;
        [Tooltip("Насколько (м) место, куда он бежит, должно быть дальше от игрока, чем он сейчас.")]
        [SerializeField, Min(0f)] private float m_EscapeMargin = 1f;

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
                ChaseDistance = m_ChaseDistance,
                RelocateSeconds = m_RelocateSeconds,
                FleeSpeed = m_FleeSpeed,
                SneakSpeed = m_SneakSpeed,
                SneakDistance = m_SneakDistance,
                PassRadius = m_PassRadius,
                EscapeMargin = m_EscapeMargin,
                CowerSearchDistance = m_CowerSearchDistance,
                PeekKey = m_PeekKey,
                SneakKey = m_SneakKey,
                CowerKey = m_CowerKey
            };

            m_Context = new FearfulContext(m_Senses, CollectCorners(), settings)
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
            m_CanBeTorn.Value = Npc.CurrentState == NpcStateId.Cower && m_Context.IsSeated;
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
