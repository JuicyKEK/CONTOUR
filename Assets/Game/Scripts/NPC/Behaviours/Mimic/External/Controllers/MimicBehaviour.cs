using Game.Scripts.Contracts;
using Game.Scripts.NPC.Behaviours.Common;
using Game.Scripts.NPC.Behaviours.Common.Controllers;
using Game.Scripts.NPC.Runtime.Core;
using Game.Scripts.Player.Runtime.Interfaces;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.Mimic.Controllers
{
    /// <summary>
    /// Мимик в подвале подражает человеку, и игрок у него на виду должен повторять за ним (слова владельца 28.12: «мимики,
    /// которые подражают человеческому поведению и игрок чтобы их не разозлить должен делать что-то похожее на их действия
    /// если будет в поле их зрения»):
    ///  1. Крутит действия: идёт, замер, присел, поднял голову (MimicRoutine). Не видит игрока - ходит или занят своим делом.
    ///     Из своего зала (Search Area у NpcController) не выходит, того, кто снаружи, не замечает.
    ///  2. Игрок делает не то - после времени на подстройку копится злость (MimicAnger); повторяет - спадает. Бег злит сразу.
    ///     Держит E - «идёт» и «замер» засчитаны; управление у игрока отнято (осмотр, подбор, рывок рычага) - злость не копится.
    ///  3. Знак ошибки: замирает и поворачивает голову, а телом поворачивается за игроком, переступая ногами (MimicTurnSteps). Злость полная - бежит и убивает (штатная погоня и убийство).
    /// Пока игрок схвачен или спрятан, мимик его не замечает.
    /// Стоящий (Is Standing) по залу не ходит: в «идёт» ждёт на месте и требует только не бежать, после погони возвращается.
    /// У зоны зала есть MimicGroup - действие, которое нужно повторять, у всех её мимиков одно, и бросается только один.
    /// Тип бота - агрессия «Фиксированное значение», агрессивный на старте; начальное и спокойное состояние - Wander.
    /// </summary>
    [JDIMonoController]
    public class MimicBehaviour : NpcBehaviourModule, IUpdateSequence, IMimicGroupMember
    {
        [Tooltip("Действия мимика, сколько они длятся, числа злости.")]
        [SerializeField] private MimicSettingsSO m_Settings;

        [Tooltip("Animator модели.")]
        [SerializeField] private Animator m_Animator;

        [Tooltip("Стоит там, где поставлен, пока его не разозлят: по залу не ходит, а после погони возвращается на место.")]
        [SerializeField] private bool m_IsStanding;

        [Inject(IsOptional = true)] private IPlayerCapture m_PlayerCapture;
        [Inject(IsOptional = true)] private IPlayerHiding m_PlayerHiding;
        [Inject(IsOptional = true)] private IPlayerHoldState m_PlayerHold;
        [Inject(IsOptional = true)] private IItemInspection m_ItemInspection;

        private MimicRoutine m_Routine;
        private MimicAnger m_Anger;
        private MimicPlayerReader m_PlayerReader;
        private MimicHall m_Hall;
        private MimicWrongState m_WrongState;
        private MimicTurnSteps m_TurnSteps;
        private MimicGroupRoutine m_Group;
        private NpcHome m_Home;
        private PlayerSightCheck m_PlayerSight;

        public MimicSettingsSO Settings => m_Settings;

        /// <summary>Злость: 0 - спокоен, 1 - бросается (для отладки и видов).</summary>
        public float AngerLevel => m_Anger != null ? m_Anger.Level.CurrentValue : 0f;

        MimicRoutine IMimicGroupMember.Routine => m_Routine;

        bool IMimicGroupMember.IsPerforming => isActiveAndEnabled && Npc.CurrentState == NpcStateId.Wander && !IsAwayFromHome;

        bool IMimicGroupMember.IsWarning => isActiveAndEnabled && Npc.CurrentState == NpcStateId.Notice;

        bool IMimicGroupMember.IsAttacking =>
            isActiveAndEnabled && Npc.CurrentState is NpcStateId.Chase or NpcStateId.Attack or NpcStateId.Perform;

        bool IMimicGroupMember.IsWalking => !m_IsStanding;

        bool IMimicGroupMember.IsPlayerSeen => isActiveAndEnabled && !IsPlayerCaptured && IsPlayerSeen();

        bool IMimicGroupMember.IsSeenByPlayer => m_PlayerSight.IsMet;

        private bool IsAwayFromHome => m_Home != null && m_Home.IsAway;

        private bool IsAttackedByOther => m_Group != null && m_Group.IsAttackedByOther(this);

        private bool IsPlayerHidden => m_PlayerHiding != null && m_PlayerHiding.IsHidden.CurrentValue;

        private bool IsPlayerCaptured => m_PlayerCapture != null && m_PlayerCapture.IsCaptured;

        private bool IsPlayerBusy => m_PlayerHold != null && m_PlayerHold.IsHolding.CurrentValue;

        protected override void RegisterOwnStates(NpcStateMachine stateMachine, NpcBlackboard blackboard)
        {
            if (m_Settings == null || m_Settings.Acts.Count == 0 || m_Animator == null)
            {
                Debug.LogError($"[NPC] '{name}': у мимика не заданы настройки, действия или Animator - он ведёт себя как обычный бот.", this);
                return;
            }

            if (Npc.SearchArea == null)
            {
                Debug.LogWarning($"[NPC] '{name}': у мимика не задан его зал (Search Area у NpcController) - он ходит где угодно.", this);
            }

            m_Hall = new MimicHall(Npc.SearchArea);
            var animations = new MimicAnimations(Npc, m_Animator, m_Settings);
            m_Home = m_IsStanding ? new NpcHome(transform) : null;
            m_Group = FindGroup();
            m_Routine = new MimicRoutine(m_Settings, animations.IsStepAt, m_IsStanding, m_Group);
            m_Anger = new MimicAnger(m_Settings, m_Routine);
            var controlTaken = new PlayerControlTakenCheck(() => Blackboard.PlayerTransform, m_ItemInspection);
            m_PlayerReader = new MimicPlayerReader(m_Settings, controlTaken, () => IsPlayerBusy);

            m_PlayerSight = new PlayerSightCheck(transform, blackboard.Definition.EyeHeight, () => Blackboard.PlayerTransform);

            m_WrongState = new MimicWrongState(m_Routine, m_Anger, m_Settings, animations, m_PlayerReader.Read, () => !IsAttackedByOther, m_Home);
            m_TurnSteps = new MimicTurnSteps(transform, m_Animator, m_Settings);

            stateMachine.Register(new MimicRoutineState(m_Routine, m_Anger, m_Hall, m_Settings, animations,
                () => m_Routine.IsLed || IsPlayerSeen(), m_Home));
            stateMachine.Register(m_WrongState);
            stateMachine.Register(new MimicChaseState(m_Anger, m_Hall, m_Settings, animations, () => IsPlayerHidden, m_Home));

            if (m_Home != null)
            {
                stateMachine.Register(new MimicReturnState(m_Anger, m_Home));
            }

            m_Group?.Add(this);
        }

        public void CustomUpdate()
        {
            if (m_Routine == null || !isActiveAndEnabled)
            {
                return;
            }

            var state = Npc.CurrentState;
            m_TurnSteps.Tick(state == NpcStateId.Notice && m_WrongState.IsSignShown, Time.deltaTime);

            // Бросился или занят командой сюжета - что делает игрок, уже не важно.
            if (state != NpcStateId.Wander && state != NpcStateId.Notice && !(state == NpcStateId.MoveTo && IsAwayFromHome))
            {
                return;
            }

            if (IsPlayerCaptured || IsAttackedByOther)
            {
                m_Anger.Reset();
                return;
            }

            m_Anger.Tick(IsPlayerSeen(), IsPlayerInHall(), m_PlayerReader.Read(), Time.deltaTime);
        }

        private void OnDisable()
        {
            m_TurnSteps?.Stop();
        }

        protected override void OnDestroy()
        {
            m_Group?.Remove(this);
            m_Anger?.Dispose();
            base.OnDestroy();
        }

        private MimicGroupRoutine FindGroup()
        {
            return Npc.SearchArea != null && Npc.SearchArea.TryGetComponent(out MimicGroup group) ? group.Routine : null;
        }

        private bool IsPlayerSeen()
        {
            return Blackboard.CanSeePlayer && IsPlayerInHall();
        }

        private bool IsPlayerInHall()
        {
            return !IsPlayerHidden && Blackboard.PlayerTransform != null && m_Hall.Contains(Blackboard.PlayerTransform.position);
        }
    }
}
