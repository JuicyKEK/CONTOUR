using Game.Scripts.Contracts;
using Game.Scripts.NPC.Behaviours.Common;
using Game.Scripts.NPC.Behaviours.Common.Controllers;
using Game.Scripts.NPC.Runtime.Core;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.Faceless.Controllers
{
    /// <summary>
    /// Что Faceless делает, пока его не разозлили.
    /// </summary>
    public enum FacelessRoutine
    {
        [InspectorName("Стоит на месте")]
        Stand = 0,

        [InspectorName("Ходит по кольцу")]
        Walk = 1
    }

    /// <summary>
    /// Faceless в подвале: на его лицо нельзя смотреть (слова владельца 28.12: «смотреть нельзя будет на Faceless», «часть из
    /// них должна стоять не подвижно»):
    ///  1. Стоит или ходит по своему кольцу (Routine). Сам игрока не ищет и шума не слышит.
    ///  2. Игрок держит его лицо у середины экрана - копится взгляд (FacelessGaze). На половине монстр трещит шеей и поворачивает
    ///     голову к игроку; отвёл глаза - взгляд спадает, и монстр возвращается к своему делу.
    ///  3. Накопилось полностью - бежит к игроку и убивает (штатная погоня и убийство). Потерял из виду или игрок спрятался -
    ///     через Lose Sight Seconds возвращается: стоящий - точно на место, ходящий - на кольцо.
    /// Пока игрок схвачен или спрятан, взгляд не копится. Управление у него отнято (осмотр, рывок рычага) - накопленное стоит на
    /// месте; уже начатую погоню это не останавливает. Знак игроку, что взгляд копится, - FacelessGazeScreenView.
    /// Тип бота - агрессия «Фиксированное значение», агрессивный на старте; начальное состояние - Idle.
    /// </summary>
    [JDIMonoController]
    public class FacelessBehaviour : NpcBehaviourModule, IUpdateSequence
    {
        [Tooltip("Числа взгляда, предупреждения и погони.")]
        [SerializeField] private FacelessGazeSettingsSO m_Settings;

        [Tooltip("Что делает, пока не разозлили. Для кольца нужен маршрут: Patrol Route у NpcController на этом же объекте.")]
        [SerializeField] private FacelessRoutine m_Routine = FacelessRoutine.Stand;

        [Tooltip("Середина лица на кости головы, синяя ось (Z) - куда оно смотрит.")]
        [SerializeField] private Transform m_Face;

        [Inject(IsOptional = true)] private IPlayerCapture m_PlayerCapture;
        [Inject(IsOptional = true)] private IPlayerHiding m_PlayerHiding;
        [Inject(IsOptional = true)] private IItemInspection m_ItemInspection;

        private readonly ReactiveProperty<float> m_NoGaze = new(0f);
        private FacelessGaze m_Gaze;
        private FacelessFace m_FaceSight;
        private PlayerControlTakenCheck m_ControlTaken;

        /// <summary>Сколько взгляда накоплено: 0 - игрок не смотрит, 1 - монстр разозлён.</summary>
        public ReadOnlyReactiveProperty<float> Gaze => m_Gaze != null ? m_Gaze.Level : m_NoGaze;

        private bool IsPlayerHidden => m_PlayerHiding != null && m_PlayerHiding.IsHidden.CurrentValue;

        protected override void RegisterOwnStates(NpcStateMachine stateMachine, NpcBlackboard blackboard)
        {
            if (m_Settings == null || m_Face == null)
            {
                Debug.LogError($"[NPC] '{name}': у Faceless не заданы настройки взгляда или точка лица - он ведёт себя как обычный бот.", this);
                return;
            }

            var home = new FacelessHome(transform);
            m_Gaze = new FacelessGaze(m_Settings);
            m_FaceSight = new FacelessFace(m_Settings, transform, m_Face, () => Blackboard.PlayerTransform);
            m_ControlTaken = new PlayerControlTakenCheck(() => Blackboard.PlayerTransform, m_ItemInspection);

            stateMachine.Register(new FacelessStandState(m_Gaze, home));
            stateMachine.Register(new FacelessPatrolState(m_Gaze));
            stateMachine.Register(new FacelessReturnState(m_Gaze, home));
            stateMachine.Register(new FacelessWarningState(m_Gaze, m_Settings));
            stateMachine.Register(new FacelessChaseState(m_Gaze, home, m_Settings, () => IsPlayerHidden));
            Npc.SetCalmState(CalmState(blackboard));
        }

        public void CustomUpdate()
        {
            if (m_Gaze == null || !isActiveAndEnabled)
            {
                return;
            }

            var state = Npc.CurrentState;

            // Уже разозлён: до конца погони взгляд ничего не меняет.
            if (state == NpcStateId.Chase)
            {
                return;
            }

            bool canBeAngered = CanBeAngered(state);

            // Игрок не может отвести глаза - накопленное ждёт, пока ему вернут управление.
            if (canBeAngered && m_ControlTaken.IsMet)
            {
                return;
            }

            float distance = 0f;
            bool isWatched = canBeAngered && m_FaceSight.IsWatched(out distance);
            m_Gaze.Tick(isWatched, distance, Time.deltaTime);
        }

        protected override void OnDestroy()
        {
            m_Gaze?.Dispose();
            m_NoGaze.Dispose();
            base.OnDestroy();
        }

        private bool CanBeAngered(NpcStateId state)
        {
            bool isCaptured = m_PlayerCapture != null && m_PlayerCapture.IsCaptured;
            return !isCaptured && !IsPlayerHidden && state != NpcStateId.Attack && state != NpcStateId.Perform;
        }

        private NpcStateId CalmState(NpcBlackboard blackboard)
        {
            if (m_Routine == FacelessRoutine.Stand)
            {
                return NpcStateId.Idle;
            }

            if (blackboard.PatrolRoute != null)
            {
                return NpcStateId.Patrol;
            }

            Debug.LogWarning($"[NPC] '{name}': Faceless должен ходить по кольцу, но у NpcController не задан маршрут (Patrol Route) - он стоит.", this);
            return NpcStateId.Idle;
        }
    }
}
