using System.Collections.Generic;
using Game.Scripts.Audio.Footsteps;
using Game.Scripts.Contracts;
using Game.Scripts.InteractionObjects.Interfaces;
using Game.Scripts.NPC.Behaviours.Common;
using Game.Scripts.NPC.Behaviours.Common.Controllers;
using Game.Scripts.NPC.Runtime.Core;
using GBS;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.PoolManager.Controllers
{
    /// <summary>
    /// PoolManager, управляющий бассейном, единственный монстр бассейна (схема владельца 29.12: «почти слепой, но хорошо слышит.
    /// В воде быстрый: стоять у края долго нельзя, длинная рука хватает с двух метров. На суше медленнее бегущего игрока. Рядом
    /// с тихим игроком шарит рукой по полу: надо отойти вприсядку. Прятаться от него - в шкафчиках раздевалок»):
    ///  1. С водой - плавает в чаше без навигационной сетки (PoolManagerSwim): на шаги, бег и вентили плывёт к краю, услышанного
    ///     игрока у края бьёт рукой из воды после знака (подъём из воды); игрока в воде глубже Deep Player Depth хватает сразу.
    ///  2. Вода слита (флаг сюжета Water Gone) - вылезает у западного края (Climb Out Point) и ходит по суше (PoolManagerCalmState):
    ///     к радио (PoolManagerNoise с Lure), по точкам суши; услышал - идёт на звук и шарит рукой (GoToLastSeen), увидел вплотную -
    ///     погоня (Chase), догнал - Kill_PoolManager. Погоня важнее радио; потеряв игрока, возвращается к радио.
    ///  3. В сауне, засов закрыт (флаг Bolted) - не выходит, слышит игрока - бьёт в дверь; печь включена (флаг Stove On) - бьёт
    ///     Door Bang Seconds, высыхает и падает (сигнал Dried, флаг Dead); тело без коллайдеров остаётся, бот выключается.
    ///     Засов открыли раньше - выходит, высыхание потом начнётся заново. Он в сауне - флаг In Sauna (для графа).
    ///  4. После загрузки с флагом Dead - сразу лежит телом у двери сауны.
    ///  5. Игрок в шкафу, без управления (осмотр, чтение) или схвачен - не слышен и не виден; пока у игрока отнято управление,
    ///     бот молчит.
    /// Тип бота: агрессия «Фиксированное значение», агрессивный на старте, зрение = Near Sight Distance настроек во все стороны,
    /// начальное и спокойное состояние - Patrol. На префабе агент выключен (в воде он не нужен), код включает его на суше.
    /// Аниматор: состояния Idle, Prowl, Rush (по Speed, скорость клипа - GaitSpeed), Swim_Loop (SwimSpeed), Swim_Idle, Listen,
    /// Swim_Reach, Climb_Out, Door_Bang, Dry_Collapse, Grope, Kill_PoolManager, Kill_FromWater.
    /// </summary>
    [JDIMonoController]
    public class PoolManagerBehaviour : NpcBehaviourModule, IUpdateSequence
    {
        [Tooltip("Числа управляющего: плавание, удар из воды, слух, суша, сауна, клипы.")]
        [SerializeField] private PoolManagerSettingsSO m_Settings;
        [Tooltip("Аниматор модели. Пусто - первый Animator в детях.")]
        [SerializeField] private Animator m_Animator;

        [Header("Чаша")]
        [Tooltip("Коробка по чаше (BoxCollider, можно триггер): X 4-29, Z 16-27, от дна до чуть выше борта. Плавает внутри неё.")]
        [SerializeField] private BoxCollider m_BowlArea;
        [Tooltip("Поверхность воды (её двигает ENV): берётся мировой Y. Пусто - вода на верху коробки чаши.")]
        [SerializeField] private Transform m_WaterSurface;
        [Tooltip("Где он стоит на борту, когда вылез (конец Climb_Out); синяя ось - от воды к стене (на запад). Корень клипа - " +
                 "в 0,75 м за краем: X 3,25, Z 21,5, Y 0.")]
        [SerializeField] private Transform m_ClimbOutPoint;
        [Tooltip("Выходы из чаши (низ ступеней, низ упавшей плиты). Игрок в пустой чаше - спокойный управляющий у них не стоит.")]
        [SerializeField] private Transform[] m_BowlExits = new Transform[0];

        [Header("Суша")]
        [Tooltip("Точки суши: зал по борту, душевые, раздевалки, холл (8-12, не ближе 0,8 м к стенам). Ходит между ними, когда ничего не слышит.")]
        [SerializeField] private Transform[] m_LandPoints = new Transform[0];
        [Tooltip("Шум, который он слышит (вентили, радио). Пусто - все PoolManagerNoise сцены.")]
        [SerializeField] private PoolManagerNoise[] m_NoiseSources = new PoolManagerNoise[0];

        [Header("Сауна")]
        [Tooltip("Коробка по сауне (BoxCollider): X 33-39, Z 21-27, Y 0-2,6. Его корень в ней - он в сауне.")]
        [SerializeField] private BoxCollider m_SaunaArea;
        [Tooltip("Где он стоит, когда бьёт в дверь изнутри; синяя ось - на дверь. Полотно двери в клипе - в 0,66 м перед корнем: " +
                 "X 33,6, Z 24, лицом на −X.")]
        [SerializeField] private Transform m_SaunaDoorPoint;
        [Tooltip("Дверь сауны (IInteractionDoor на полотне). Пусто - найдётся сама по проёму (NpcDoorway) у полотна. Стоит в проёме, а " +
                 "дверь закрыли - он сразу распахивает её обратно: створка не проходит сквозь него, засов не задвигается.")]
        [SerializeField] private MonoBehaviour m_SaunaDoor;

        [Header("Сюжет (GBS)")]
        [Tooltip("Вода слита вся (ставит граф 7) - вылезает и ходит по суше.")]
        [SerializeField, StoryKey(StoryKeyKind.Flag)] private string m_WaterGoneFlag = "Pool/Water/Gone";
        [Tooltip("Засов сауны закрыт.")]
        [SerializeField, StoryKey(StoryKeyKind.Flag)] private string m_BoltedFlag = "Pool/Sauna/Bolted";
        [Tooltip("Печь сауны включена.")]
        [SerializeField, StoryKey(StoryKeyKind.Flag)] private string m_StoveOnFlag = "Pool/Sauna/StoveOn";
        [Tooltip("Пишет он: 1, пока он в сауне.")]
        [SerializeField, StoryKey(StoryKeyKind.Flag)] private string m_InSaunaFlag = "Pool/Manager/InSauna";
        [Tooltip("Пишет он: высох и упал (один раз).")]
        [SerializeField, StoryKey(StoryKeyKind.Signal)] private string m_DriedSignal = "Pool/Manager/Dried";
        [Tooltip("Пишет он: мёртв. После загрузки с этим флагом сразу лежит телом.")]
        [SerializeField, StoryKey(StoryKeyKind.Flag)] private string m_DeadFlag = "Pool/Manager/Dead";

        [Inject(IsOptional = true)] private IPlayerNoise m_Noise;
        [Inject(IsOptional = true)] private IPlayerSteps m_Steps;
        [Inject(IsOptional = true)] private IPlayerHiding m_Hiding;
        [Inject(IsOptional = true)] private IPlayerCapture m_Capture;
        [Inject(IsOptional = true)] private IItemInspection m_ItemInspection;

        private readonly CompositeDisposable m_Disposables = new();
        private PoolManagerMind m_Mind;
        private PoolManagerCalmState m_Calm;
        private bool m_IsPhaseChecked;
        private bool m_IsOff;

        /// <summary>Что делает сейчас (для отладки): вода/суша и шаг.</summary>
        public string Step => m_Calm != null ? m_Calm.StepName : "-";

        /// <summary>Общее состояние (для проверки и отладки).</summary>
        public PoolManagerMind Mind => m_Mind;

        protected override void RegisterOwnStates(NpcStateMachine stateMachine, NpcBlackboard blackboard)
        {
            if (m_Settings == null)
            {
                Debug.LogError($"[NPC] '{name}': у PoolManager не заданы настройки (PoolManagerSettingsSO) - он ведёт себя как обычный бот.", this);
                return;
            }

            if (m_Animator == null)
            {
                m_Animator = GetComponentInChildren<Animator>(true);
            }

            if (m_BowlArea == null)
            {
                Debug.LogWarning($"[NPC] '{name}': у PoolManager не задана коробка чаши (Bowl Area) - плавает там, где стоит.", this);
            }

            if (m_Hiding == null)
            {
                Debug.LogWarning($"[NPC] '{name}': в сцене нет шкафов-укрытий (IPlayerHiding) - PoolManager слышит игрока и в шкафу.", this);
            }

            var controlTaken = new PlayerControlTakenCheck(() => Blackboard.PlayerTransform, m_ItemInspection);
            var senses = new PoolManagerSenses(m_Settings, transform, m_Hiding, m_Capture, controlTaken, m_Steps, m_Noise, CollectNoises())
                .AddTo(m_Disposables);
            var body = new PoolManagerBody(m_Settings, m_Animator, blackboard.Agent, transform);
            var story = new PoolManagerStory(m_WaterGoneFlag, m_BoltedFlag, m_StoveOnFlag, m_InSaunaFlag, m_DriedSignal, m_DeadFlag);
            var bowl = new PoolManagerBowl(m_Settings, m_BowlArea, m_WaterSurface, m_ClimbOutPoint, transform);
            body.SetSound(key => Npc.PlayActionSound(key), () => Npc.StopActionLoops());
            var swim = new PoolManagerSwim(m_Settings, bowl, body, senses, story, transform, () => Blackboard.PlayerTransform, KillFromWater,
                message => Npc.LogDebug(message));
            m_Mind = new PoolManagerMind(m_Settings, senses, body, story, bowl, swim, m_SaunaArea, m_SaunaDoorPoint, m_LandPoints, m_BowlExits,
                transform);
            m_Mind.SaunaDoor = m_SaunaDoor as IInteractionDoor;
            m_Calm = new PoolManagerCalmState(m_Mind, OnDied);

            stateMachine.Register(m_Calm);
            stateMachine.Register(new PoolManagerGoToSoundState(m_Mind));
            stateMachine.Register(new PoolManagerChaseState(m_Mind));
            stateMachine.Register(new PoolManagerSearchState());
            Npc.SetCalmState(NpcStateId.Patrol);
            Npc.LogDebug($"PoolManager: шумов {senses.Noises.Count}, точек суши {m_Mind.LandPoints.Count}, выходов из чаши {m_Mind.BowlExits.Count}");
        }

        public void CustomUpdate()
        {
            if (m_Mind == null || m_IsOff)
            {
                return;
            }

            if (!m_IsPhaseChecked)
            {
                m_IsPhaseChecked = true;
                CheckPhaseAfterLoad();

                if (m_IsOff)
                {
                    return;
                }
            }

            var senses = m_Mind.Senses;
            m_Mind.Story.SetInSauna(m_Mind.Phase == PoolManagerPhase.Land && m_Mind.IsInSauna);
            m_Mind.Body.SetCapsuleInWater(m_Mind.Phase == PoolManagerPhase.Water && m_Mind.Swim.IsFloating);
            m_Mind.Body.SetMuted(senses.IsControlTaken && !senses.IsPlayerCaptured, Time.deltaTime);

            if (m_Mind.Phase == PoolManagerPhase.Land)
            {
                m_Mind.Body.UpdateGait();

                if (m_Mind.KeepDoorwayOpen(Npc.GetDoorOpener(false), Blackboard.Definition.DoorDetectionMask))
                {
                    Npc.LogDebug("стоит в проёме - дверь сауны распахнул обратно");
                }
            }
        }

        protected override void OnDestroy()
        {
            m_Disposables.Dispose();
            base.OnDestroy();
        }

        // Состояние сюжета восстановлено из сейва до первого кадра: мёртв - тело у двери сауны, вода слита - на борту.
        private void CheckPhaseAfterLoad()
        {
            var story = m_Mind.Story;

            if (story.IsDead)
            {
                if (m_SaunaDoorPoint != null)
                {
                    transform.SetPositionAndRotation(m_SaunaDoorPoint.position, Quaternion.Euler(0f, m_SaunaDoorPoint.eulerAngles.y, 0f));
                    m_Mind.Body.SetAgent(false, transform.position);
                    transform.position = m_Mind.FindCorpsePlace(Blackboard.PlayerTransform, out _);
                }

                m_Mind.Phase = PoolManagerPhase.Dead;
                m_Mind.Body.PlayEnd(PoolManagerBody.DryCollapseState);
                m_Mind.Body.BecomeBody();
                Npc.LogDebug("загрузка: управляющий уже мёртв - лежит телом");
                TurnOff();
                return;
            }

            if (story.IsWaterGone && m_Mind.Phase == PoolManagerPhase.Water)
            {
                var point = m_ClimbOutPoint != null ? m_ClimbOutPoint : transform;
                transform.rotation = Quaternion.Euler(0f, point.eulerAngles.y, 0f);
                m_Mind.Swim.SkipToLand();
                m_Mind.Phase = PoolManagerPhase.Land;
                m_Mind.Body.SetAgent(true, point.position);
                m_Mind.Body.Locomotion();
                Npc.LogDebug("загрузка: вода уже слита - на борту");
            }
        }

        // Хватка из воды: игрок сам в воде - Kill_PoolManager, с борта - Kill_FromWater (профиль анимаций управляющего).
        private void KillFromWater(bool isDeepWater)
        {
            if (Blackboard.Definition != null && Blackboard.Definition.AnimationProfile is PoolManagerAnimationProfileSO profile)
            {
                profile.UseDeepWaterKill(isDeepWater);
            }

            Npc.KillInReach();
        }

        private void OnDied()
        {
            TurnOff();
        }

        // Тело: бот выключен (звуки стихают), аниматор держит последний кадр.
        private void TurnOff()
        {
            m_IsOff = true;
            Npc.enabled = false;
        }

        private IEnumerable<IPoolManagerNoise> CollectNoises()
        {
            var list = new List<IPoolManagerNoise>();

            foreach (var source in m_NoiseSources)
            {
                if (source != null)
                {
                    list.Add(source);
                }
            }

            if (list.Count > 0)
            {
                return list;
            }

            foreach (var source in FindObjectsByType<PoolManagerNoise>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (source.gameObject.scene == gameObject.scene)
                {
                    list.Add(source);
                }
            }

            return list;
        }
    }
}
