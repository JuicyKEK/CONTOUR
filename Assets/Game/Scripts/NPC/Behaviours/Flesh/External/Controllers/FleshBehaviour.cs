using AZE.AdvancedFirstPerson;
using Game.Scripts.Contracts;
using Game.Scripts.NPC.Behaviours.Common;
using Game.Scripts.NPC.Behaviours.Common.Controllers;
using Game.Scripts.NPC.Runtime.Controllers;
using Game.Scripts.NPC.Runtime.Core;
using Game.Scripts.NPC.Runtime.Interfaces;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.Flesh.Controllers
{
    /// <summary>
    /// Flesh_3 в гигантском морозильнике (слова владельца 28.12: «игроку надо будет убегать от монстра, единственный способ
    /// спастись от которого это будет забегать за углы, чтобы монстр терял игрока или сидеть за стенами и стойками или
    /// разделочными столами»):
    ///  1. Бродит по морозильнику сам, без точек: места выбирает на своём NavMesh, где давно не был (FleshRoamState).
    ///  2. Видит игрока (конус и луч - зрение типа бота) - погоня. На прямой быстрее бегущего игрока, на поворотах тяжёлый:
    ///     теряет скорость, его заносит (FleshChaseState, FleshHeavyTurns).
    ///  3. Игрок забежал за угол - бот теряет его: бежит туда, где видел последним, осматривается, ищет вокруг, снова бродит.
    ///     Потерял игрока, и его занесло на повороте, - не может увидеть его снова, пока занос не кончится, корпус не
    ///     повернётся по ходу и не пройдёт Skid Blind Pause; ближе Skid Blind Near Distance видит всегда (FleshSkidBlindness).
    ///  4. Присевший за столом, стойкой или стеной не виден: присевшего бот видит только сбоку - луч горизонтально на высоте
    ///     низа его корпуса от места бота (FleshSight), через верх укрытия не видит даже вплотную; кого не видит, не хватает.
    ///     Стоящего за столом видно (штатное зрение: голова или грудь).
    ///  5. Догнал - атака типа бота (убийство). Клип Kill в профиле анимаций - игрок схвачен в начале рывка, убийство клипом
    ///     продолжает рывок с его кадра, руки игрока - PlayerHands (FleshKill); клипа нет - штатная гибель. Игрок стоит там, куда туша не
    ///     встаёт (щель в островке), и бот его видит - хватает через низкое укрытие с Reach Over Distance (FleshReach,
    ///     FleshAttackState); через высокую часть и стены не хватает. Хватает через укрытие клипом LungeOver и отходит
    ///     назад, чтобы тело не вошло в стол (FleshGrabRecoil); игрока переносит над укрытием на пол перед собой в Lift Land
    ///     Distance (1,9 м - под клип убийства) от места после отхода (FleshGrabLift, выключается галочкой).
    ///  6. Из морозильника не выходит: его NavMesh только там; дверь на кухню - граница области Freezer, за ней игрок в
    ///     безопасности.
    ///  7. Слух (бег слышно, присед нет) - выключен в настройках: владелец о нём не говорил.
    ///  8. Занос на повороте - в аниматор модели (Skid, SkidSide), аниматор смешивает его с бегом. В начале заноса один раз
    ///     звук по ключу Skid Sound Key из профиля звуков (FleshSkidSound); пока игрок схвачен и в убийстве - молчит.
    /// Тип бота - агрессия "Фиксированное значение", агрессивный на старте; начальное и спокойное состояние - Patrol.
    /// </summary>
    [JDIMonoController]
    public class FleshBehaviour : NpcBehaviourModule, IUpdateSequence
    {
        [Tooltip("Числа погони Flesh_3 (брожение, тяжёлые повороты, осмотр, слух).")]
        [SerializeField] private FleshHuntSettingsSO m_Settings;
        [Tooltip("Морозильник: область (NpcSearchArea - коллайдеры-триггеры), где бот бродит и охотится. Дверь на кухню - её " +
                 "граница: игрок за ней в безопасности. Пусто - область поиска бота (NpcController); нет и её - граница только " +
                 "по NavMesh бота.")]
        [SerializeField] private NpcSearchArea m_Freezer;
        [Tooltip("Аниматор модели: в него каждый кадр идёт занос на повороте - Skid (0 - прямая, 1 - крутой поворот, как " +
                 "Turn Slowdown) и SkidSide (-1 влево, 1 вправо). Пусто - первый Animator в детях; параметров нет - не выставляются.")]
        [SerializeField] private Animator m_Animator;
        [Tooltip("Руки игрока в убийстве клипом: Animator префаба PlayerHands_Flesh_3 (состояние то же, что у клипа). В префабе " +
                 "выключен; на убийство включается там же, где модель, и играет ту же анимацию с того же кадра (как манекен у " +
                 "продавщицы). Пусто - без рук.")]
        [SerializeField] private Animator m_PlayerHands;

        private static readonly int s_SkidHash = Animator.StringToHash("Skid");
        private static readonly int s_SkidSideHash = Animator.StringToHash("SkidSide");

        [Inject] private IPlayerNoise m_Noise;
        [Inject(IsOptional = true)] private IPlayerCapture m_PlayerCapture;

        private readonly CompositeDisposable m_Disposables = new();
        private FleshVisitMemory m_Visits;
        private FleshHeavyTurns m_Turns;
        private FleshSkidBlindness m_Blindness;
        private FleshSenses m_Senses;
        private FleshReach m_Reach;
        private FleshGrabRecoil m_Recoil;
        private FleshGrabLift m_Lift;
        private FleshSkidSound m_SkidSound;
        private PlayerMovementStateMachine m_PlayerMovement;
        private bool m_HasSkidParameters;

        /// <summary>Насколько бот сейчас сбросил скорость на повороте: 0 - прямая, 1 - крутой поворот (для отладки).</summary>
        public float TurnSlowdown => m_Turns?.Slowdown ?? 0f;

        /// <summary>Игрок присел за укрытием, и бот его не видит, хотя штатное зрение видит его голову (для отладки).</summary>
        public bool IsPlayerHidingCrouched => m_Senses != null && m_Senses.IsPlayerHidingCrouched;

        /// <summary>Игрок там, куда туша не встаёт ближе Catch Distance, - захват только через укрытие (для отладки).</summary>
        public bool IsPlayerOutOfReach => m_Reach != null && m_Reach.IsPlayerOutOfReach;

        /// <summary>Потерял игрока на заносе и пока не может его увидеть (для отладки).</summary>
        public bool IsBlindAfterSkid => m_Blindness != null && m_Blindness.IsBlind;

        /// <summary>Сколько раз прозвучал занос (для отладки).</summary>
        public int SkidSoundCount => m_SkidSound?.Count ?? 0;

        protected override void RegisterOwnStates(NpcStateMachine stateMachine, NpcBlackboard blackboard)
        {
            if (m_Settings == null)
            {
                Debug.LogError($"[NPC] '{name}': у Flesh_3 не заданы настройки погони (FleshHuntSettingsSO) - он ведёт себя как " +
                               "обычный бот.", this);
                return;
            }

            BindAnimator();
            var area = m_Freezer != null ? m_Freezer : Npc.SearchArea;

            if (area == null)
            {
                Debug.LogWarning($"[NPC] '{name}': у Flesh_3 нет области морозильника (Freezer) - граница только по его NavMesh, " +
                                 "игрок за дверью для него не в безопасности.", this);
            }

            var arena = new FleshArena(blackboard, area, m_Settings.RoamRadius);
            m_Turns = new FleshHeavyTurns(m_Settings, StraightSpeed);
            m_Blindness = new FleshSkidBlindness(transform, m_Turns, m_Settings);
            m_SkidSound = new FleshSkidSound(m_Settings);
            var sight = new FleshSight(transform, blackboard.Definition, m_Settings.CrouchedSightPoint, m_Blindness);
            var senses = m_Senses = new FleshSenses(arena, sight, CreateHearing());
            var border = new FleshBorderCheck(arena, () => Blackboard?.PlayerTransform);
            m_Visits = new FleshVisitMemory(m_Settings.RoamCellSize);
            m_Reach = new FleshReach(arena, transform, blackboard.Definition, m_Settings);
            m_Recoil = new FleshGrabRecoil(transform, m_Settings);
            m_Lift = new FleshGrabLift(transform, m_Settings, m_Recoil);
            m_Recoil.SetPlayerCarried(() => m_Lift.OwnsPlayer);
            var kill = new FleshKill(m_Settings, () => m_PlayerCapture, m_Animator, m_PlayerHands);

            var chase = new FleshChaseState(senses, arena, m_Turns, m_Reach);

            stateMachine.Register(new FleshRoamState(senses, new FleshRoamPicker(arena, m_Visits, m_Settings), m_Settings));
            stateMachine.Register(chase);
            stateMachine.Register(new FleshAttackState(m_Reach, m_Recoil, m_Lift, kill, m_Settings));
            stateMachine.Register(new FleshGoToLastSeenState(senses, arena, m_Turns, border, m_Settings, chase));
            stateMachine.Register(new FleshPerformState(senses, m_Settings.LookAroundKey));
            stateMachine.Register(new FleshSearchState(senses));
        }

        protected override void OnDestroy()
        {
            m_Disposables.Dispose();
            base.OnDestroy();
        }

        public void CustomUpdate()
        {
            if (!isActiveAndEnabled || m_Visits == null || !Npc.IsInitialized)
            {
                return;
            }

            m_Visits.Mark(transform.position, Time.time);
            m_Recoil.Tick(Time.deltaTime);
            m_Lift.Tick(Time.deltaTime);

            if (m_HasSkidParameters && m_Animator.isActiveAndEnabled)
            {
                m_Animator.SetFloat(s_SkidHash, m_Turns.Slowdown);
                m_Animator.SetFloat(s_SkidSideHash, m_Turns.TurnSide);
            }

            TickSkidSound();
        }

        // Начало заноса - один раз звук по ключу из профиля звуков, только звук: занос в аниматоре смешивается сам.
        private void TickSkidSound()
        {
            string key = m_Settings.SkidSoundKey;
            bool isMuted = string.IsNullOrEmpty(key) || IsSkidMuted();

            if (!m_SkidSound.Tick(m_Turns.Slowdown, isMuted, Time.time))
            {
                return;
            }

            Npc.PlayActionSound(key);
            Npc.LogDebug($"занос на повороте - звук '{key}'");
        }

        // Пока игрок схвачен (рывок, захват через укрытие) и в убийстве занос не звучит.
        private bool IsSkidMuted()
        {
            var state = Npc.CurrentState;
            return state == NpcStateId.Attack || state == NpcStateId.Perform || (m_PlayerCapture != null && m_PlayerCapture.IsCaptured);
        }

        private void BindAnimator()
        {
            if (m_Animator == null)
            {
                m_Animator = GetComponentInChildren<Animator>(true);
            }

            m_HasSkidParameters = false;

            if (m_Animator == null || m_Animator.runtimeAnimatorController == null)
            {
                return;
            }

            bool skid = false;
            bool side = false;

            foreach (var parameter in m_Animator.parameters)
            {
                skid |= parameter.nameHash == s_SkidHash && parameter.type == AnimatorControllerParameterType.Float;
                side |= parameter.nameHash == s_SkidSideHash && parameter.type == AnimatorControllerParameterType.Float;
            }

            m_HasSkidParameters = skid && side;
        }

        private INpcHearing CreateHearing()
        {
            if (!m_Settings.HearingEnabled)
            {
                return null;
            }

            if (m_Noise == null)
            {
                Debug.LogWarning($"[NPC] '{name}': в сцене нет шума игрока (IPlayerNoise, PlayerNoiseController) - Flesh_3 " +
                                 "игрока не слышит.", this);
            }

            return new NpcHearing(m_Noise, transform, m_Settings.HearingMaxHeight).AddTo(m_Disposables);
        }

        // Скорость на прямой - от бега игрока (его настройки), чтобы бот был быстрее него и после правки скорости игрока.
        private float StraightSpeed()
        {
            float run = PlayerRunSpeed();
            return run > 0f ? run * m_Settings.StraightSpeedFactor : Blackboard.Definition.ChaseSpeed;
        }

        private float PlayerRunSpeed()
        {
            var player = Blackboard?.PlayerTransform;

            if (m_PlayerMovement == null && player != null)
            {
                m_PlayerMovement = player.GetComponentInParent<PlayerMovementStateMachine>();

                if (m_PlayerMovement == null)
                {
                    m_PlayerMovement = player.root.GetComponentInChildren<PlayerMovementStateMachine>();
                }
            }

            return m_PlayerMovement != null ? m_PlayerMovement.RunSpeed : 0f;
        }
    }
}
