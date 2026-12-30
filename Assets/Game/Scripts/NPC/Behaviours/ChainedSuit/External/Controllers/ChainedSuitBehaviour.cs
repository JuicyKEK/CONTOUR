using System.Collections.Generic;
using Game.Scripts.Audio.Footsteps;
using Game.Scripts.Contracts;
using Game.Scripts.Lab.Runtime.Data;
using Game.Scripts.Lab.Runtime.Interfaces;
using Game.Scripts.NPC.Behaviours.Common;
using Game.Scripts.NPC.Behaviours.Common.Controllers;
using Game.Scripts.NPC.Runtime.Controllers;
using Game.Scripts.NPC.Runtime.Core;
using GBS;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;
using UnityEngine.AI;

namespace Game.Scripts.NPC.Behaviours.ChainedSuit.Controllers
{
    /// <summary>
    /// ChainedSuit, монстр зала поимки лаборатории. Твёрдо от владельца: учёные оставили системы обездвиживания, игрок сковывает
    /// ими ChainedSuit, в конце тот на коленях, цепи на шее и руках, руки растянуты. Остальное - черновик, числа в настройках.
    ///  1. Свободен: стоит и слушает (Patrol). Идёт на шум (GoToLastSeen): шаги игрока слышит, только когда его цепи молчат -
    ///     пока идёт, мечется или бьёт, и ещё Chain Quiet Seconds после; лебёдки (ILabNoise) слышит всегда и идёт в центр круга
    ///     лебёдки, где Noise Listen Seconds стоит и слушает (окно для рычага). Видит (зрение типа бота) - погоня, рядом и на той же
    ///     высоте - убийство Kill_ChainedSuit.
    ///  2. На привязи за одну руку (лебёдка, IWinchTarget): лебёдка отпускает цепь до Leash Length (настройки лебёдки), дальше он не
    ///     ходит; игрок у края - бьёт цепью свободной рукой (ChainSwing): достала - убийство. Лебёдка «любой руки» берёт руку со
    ///     своей стороны от Hold Point; в первые кадры захвата он доворачивается к лебёдкам боком.
    ///  3. Скован за обе руки (Bound): лебёдки тянут его к Hold Point (лицом туда, куда смотрит точка), там мечется; через Bound
    ///     Seconds рука, пойманная раньше, вырывается - её лебёдку заводят снова, стопор снимать не надо.
    ///  4. Скован за шею (только при двух скованных руках): на коленях навсегда (Kneel), не убивает; капсула ниже, агент выключен.
    ///     Флаг Bound Flag переживает загрузку: после неё он сразу на коленях (в Kneel Point, если задана), лебёдки цепляются сами.
    ///  5. Охотится, только пока ноги игрока в зоне охоты (Hunt Area: коробки NpcSearchArea по полу зала и обеим лестницам) и
    ///     (если задан) поднят Hunt Flag; игрок за стеклом среднего этажа или в рельсовом туннеле - не виден и не слышен, из погони
    ///     он идёт домой (где стоит в сцене). Игрок в шкафу, схвачен или без управления - тоже не виден и не слышен.
    /// Порядок боя ведёт граф GBS по сигналам: поймана рука, рука вырвалась, скован полностью.
    /// Аниматор: Idle, Walk, Run (по Speed), ChainSwing, Kill_ChainedSuit, Snare_L, Snare_R, Leashed_Idle, Bound_Thrash,
    /// Snare_Neck_Kneel, Kneel_Idle. Точки на теле (запястья, загривок) - объекты модели по именам из настроек.
    /// </summary>
    [JDIMonoController]
    public class ChainedSuitBehaviour : NpcBehaviourModule, IUpdateSequence, IWinchTarget
    {
        // Корень за краем привязи дальше чем на столько метров - его возвращают на край.
        private const float LeashSnapTolerance = 0.15f;
        private const float NavMeshSnapDistance = 1f;

        [Tooltip("Числа ChainedSuit: слух, убийство по высоте, удар цепью, оковы, точки на теле, капсула на коленях.")]
        [SerializeField] private ChainedSuitSettingsSO m_Settings;
        [Tooltip("Аниматор модели. Пусто - первый Animator в детях.")]
        [SerializeField] private Animator m_Animator;
        [Tooltip("Капсула тела (на коленях становится ниже). Пусто - CapsuleCollider на этом объекте.")]
        [SerializeField] private CapsuleCollider m_Body;
        [Tooltip("Зона охоты: NpcSearchArea с коробками по полу зала и обеим лестницам до верхних площадок. Ноги игрока вне её - он " +
                 "игрока не видит и не слышит. Пусто - охотится везде.")]
        [SerializeField] private NpcSearchArea m_HuntArea;
        [Tooltip("Точка удержания в центре зала (синяя ось - куда он там смотрит, спиной к лебёдке шеи): сюда лебёдки тянут " +
                 "скованного за обе руки. Справа от неё - лебёдка правой руки, слева - левой. Пусто - остаётся, где взяли вторую руку.")]
        [SerializeField] private Transform m_HoldPoint;
        [Tooltip("Где он стоит на коленях после загрузки (синяя ось - куда смотрит). Пусто - точка удержания; нет и её - там, где " +
                 "стоит в сцене.")]
        [SerializeField] private Transform m_KneelPoint;
        [Tooltip("Шум, который он слышит (лебёдки, ILabNoise). Пусто - все такие в сценах.")]
        [SerializeField] private MonoBehaviour[] m_Noises = new MonoBehaviour[0];

        [Header("Сюжет (GBS)")]
        [Tooltip("Пишет он: зажим взял руку (каждый раз).")]
        [SerializeField, StoryKey(StoryKeyKind.Signal)] private string m_HandCaughtSignal = "Lab/ChainedSuit/HandCaught";
        [Tooltip("Пишет он: скованный за обе руки вырвал одну.")]
        [SerializeField, StoryKey(StoryKeyKind.Signal)] private string m_HandFreedSignal = "Lab/ChainedSuit/HandFreed";
        [Tooltip("Пишет он: зажим взял шею - скован полностью.")]
        [SerializeField, StoryKey(StoryKeyKind.Signal)] private string m_FullyBoundSignal = "Lab/ChainedSuit/FullyBound";
        [Tooltip("Пишет он: скован полностью. После загрузки с этим флагом сразу на коленях.")]
        [SerializeField, StoryKey(StoryKeyKind.Flag)] private string m_BoundFlag = "Lab/ChainedSuit/Bound";
        [Tooltip("Необязательно: охотится, только пока этот флаг поднят. Пусто - охота всегда (в зоне охоты).")]
        [SerializeField, StoryKey(StoryKeyKind.Flag)] private string m_HuntFlag;

        [Inject(IsOptional = true)] private IPlayerSteps m_Steps;
        [Inject(IsOptional = true)] private IPlayerHiding m_Hiding;
        [Inject(IsOptional = true)] private IPlayerCapture m_Capture;
        [Inject(IsOptional = true)] private IItemInspection m_ItemInspection;

        private readonly CompositeDisposable m_Disposables = new();
        private ChainedSuitMind m_Mind;
        private ChainedSuitArmAim m_ArmAim;
        // Манжета по предплечью: предплечье, кисть, точка сверху рукава - левая (0-2) и правая (3-5) рука.
        private readonly Transform[] m_GripBones = new Transform[6];
        private ChainedSuitSnaredState m_Snared;
        private ChainedSuitBoundState m_Bound;
        private PlayerControlTakenCheck m_ControlTaken;
        private bool m_IsLoadChecked;

        /// <summary>Общее для состояний (для проверки и отладки).</summary>
        public ChainedSuitMind Mind => m_Mind;

        /// <summary>Что с ним сейчас (для отладки).</summary>
        public string Phase
        {
            get
            {
                if (m_Mind == null)
                {
                    return "-";
                }

                var bonds = m_Mind.Bonds;
                return bonds.IsKneeling ? "на коленях" : bonds.IsBound ? (m_Bound.IsDragging ? "тянут к точке удержания" : $"скован за руки, {m_Bound.SecondsLeft:0} с") :
                    bonds.IsLeashed ? "на привязи" : m_Mind.IsInListenWindow ? "слушает у лебёдки" : "свободен";
            }
        }

        public Vector3 Position => transform.position;
        public bool IsBoundForever => m_Mind != null && m_Mind.Bonds.IsForever;

        protected override void RegisterOwnStates(NpcStateMachine stateMachine, NpcBlackboard blackboard)
        {
            if (m_Settings == null)
            {
                Debug.LogError($"[NPC] '{name}': у ChainedSuit не заданы настройки (ChainedSuitSettingsSO) - он ведёт себя как обычный бот.", this);
                return;
            }

            if (m_Animator == null)
            {
                m_Animator = GetComponentInChildren<Animator>(true);
            }

            if (m_Body == null)
            {
                m_Body = GetComponent<CapsuleCollider>();
            }

            m_ControlTaken = new PlayerControlTakenCheck(() => Blackboard.PlayerTransform, m_ItemInspection);
            var bonds = new ChainedSuitBonds(transform, FindPoint(m_Settings.LeftPointName), FindPoint(m_Settings.RightPointName),
                FindPoint(m_Settings.NeckPointName), m_HoldPoint);
            var ears = new ChainedSuitEars(m_Settings, transform, m_Steps, CanHearPlayerAt, CollectNoises).AddTo(m_Disposables);
            var story = new ChainedSuitStory(m_HandCaughtSignal, m_HandFreedSignal, m_FullyBoundSignal, m_BoundFlag, m_HuntFlag);
            var body = new ChainedSuitBody(Npc, m_Animator, m_Body, blackboard.Agent, m_Settings, GetComponent<AudioSource>());
            m_Mind = new ChainedSuitMind(m_Settings, bonds, ears, story, body, transform, m_HoldPoint, IsPlayerOut, IsInHuntArea);
            m_ArmAim = new ChainedSuitArmAim(m_Settings, bonds, transform);
            m_Snared = new ChainedSuitSnaredState(m_Mind);
            m_Bound = new ChainedSuitBoundState(m_Mind);

            stateMachine.Register(new ChainedSuitListenState(m_Mind));
            stateMachine.Register(new ChainedSuitGoToNoiseState(m_Mind));
            stateMachine.Register(new ChainedSuitChaseState(m_Mind));
            stateMachine.Register(new ChainedSuitAttackState(m_Mind));
            stateMachine.Register(m_Snared);
            stateMachine.Register(m_Bound);
            stateMachine.Register(new ChainedSuitKneelState(m_Mind));
            Npc.SetCalmState(NpcStateId.Patrol);
            Npc.LogDebug($"ChainedSuit: зона охоты {(m_HuntArea != null ? m_HuntArea.name : "не задана")}, точки " +
                         $"{bonds.Point(ChainedSuitSlot.LeftHand).name}/{bonds.Point(ChainedSuitSlot.RightHand).name}/" +
                         $"{bonds.Point(ChainedSuitSlot.Neck).name}");
        }

        public void CustomUpdate()
        {
            if (m_Mind == null || !Npc.IsInitialized)
            {
                return;
            }

            if (!m_IsLoadChecked)
            {
                m_IsLoadChecked = true;
                CheckBoundAfterLoad();
            }

            var state = Npc.CurrentState;
            var agent = Blackboard.Agent;
            bool isMoving = agent != null && agent.isActiveAndEnabled && agent.velocity.magnitude > m_Settings.ClinkSpeed;
            bool isJerking = state is NpcStateId.Snared or NpcStateId.Bound || (state == NpcStateId.Attack && m_Mind.Bonds.IsLeashed);
            m_Mind.Ears.SetClinking(isMoving || isJerking);
            KeepOnLeash();
        }

        public Transform GetSnarePoint(WinchCatch what, Vector3 from)
        {
            return CanBeSnared() && m_Mind.Bonds.TryResolve(what, from, out var slot) ? m_Mind.Bonds.Point(slot) : null;
        }

        public bool TrySnare(WinchCatch what, IWinchHold hold, out Transform point)
        {
            point = null;

            if (!CanBeSnared() || hold == null || !m_Mind.Bonds.TryResolve(what, hold.Anchor, out var slot))
            {
                return false;
            }

            var bonds = m_Mind.Bonds;
            point = bonds.Point(slot);
            bonds.Bind(slot, hold);

            if (slot == ChainedSuitSlot.Neck)
            {
                m_Mind.Story.FullyBound();
                m_Mind.Jerk = ChainedSuitJerk.Neck;
                Npc.LogDebug("зажим взял шею - скован полностью");
            }
            else
            {
                m_Mind.Story.HandCaught();
                m_Mind.Jerk = slot == ChainedSuitSlot.LeftHand ? ChainedSuitJerk.LeftHand : ChainedSuitJerk.RightHand;
                Npc.LogDebug($"зажим взял руку {slot}, рук скованы: {bonds.HandCount}");
            }

            if (Npc.CurrentState == NpcStateId.Snared)
            {
                m_Snared.Restart(Blackboard);
            }
            else
            {
                Npc.ForceState(NpcStateId.Snared);
            }

            return true;
        }

        public bool TryRestore(WinchCatch what, IWinchHold hold, out Transform point)
        {
            point = null;

            if (m_Mind == null || hold == null || !m_Mind.Bonds.TryResolveRestore(what, hold.Anchor, out var slot))
            {
                return false;
            }

            m_Mind.Bonds.Attach(slot, hold);
            point = m_Mind.Bonds.Point(slot);
            return true;
        }

        /// <summary>
        /// Цепь тугая: скован и растянут (обе руки или на коленях) или его только что дёрнуло захватом руки. На привязи одной рукой -
        /// провисает.
        /// </summary>
        public bool IsTaut(IWinchHold hold)
        {
            if (m_Mind == null)
            {
                return false;
            }

            var bonds = m_Mind.Bonds;
            return bonds.IsBound || bonds.IsKneeling || Time.time < m_Mind.TautUntil;
        }

        /// <summary>
        /// Манжета на руке - по предплечью: вперёд от кисти к локтю, верхом к точке сверху рукава (Grip Up). Шея и неизвестная лебёдка
        /// - нет (зажим по цепи).
        /// </summary>
        public bool TryGetGripRotation(IWinchHold hold, out Quaternion rotation)
        {
            rotation = Quaternion.identity;

            if (m_Mind == null || m_Settings == null || !m_Mind.Bonds.TryGetSlot(hold, out var slot) || slot == ChainedSuitSlot.Neck)
            {
                return false;
            }

            bool isLeft = slot == ChainedSuitSlot.LeftHand;
            int i = isLeft ? 0 : 3;

            if (m_GripBones[i] == null)
            {
                string suffix = isLeft ? m_Settings.LeftSuffix : m_Settings.RightSuffix;
                m_GripBones[i] = FindPoint(m_Settings.ForeArmName + suffix);
                m_GripBones[i + 1] = FindPoint(m_Settings.HandName + suffix);
                m_GripBones[i + 2] = FindPoint(isLeft ? m_Settings.GripUpLeftName : m_Settings.GripUpRightName);
            }

            var foreArm = m_GripBones[i];
            var hand = m_GripBones[i + 1];
            var up = m_GripBones[i + 2];

            if (foreArm == null || hand == null || up == null)
            {
                return false;
            }

            var forward = foreArm.position - hand.position;

            if (forward.sqrMagnitude < 0.000001f)
            {
                return false;
            }

            rotation = Quaternion.LookRotation(forward, up.position - hand.position);
            return true;
        }

        /// <summary>Поправка рук по линии цепи - после анимации этого кадра, до цепей лебёдок (WinchView рисует позже).</summary>
        public float ArmAimDegrees => m_ArmAim != null ? Mathf.Max(m_ArmAim.LastDegrees.x, m_ArmAim.LastDegrees.y) : 0f;

        private void LateUpdate()
        {
            m_ArmAim?.Apply(Time.deltaTime);
        }

        protected override void OnDestroy()
        {
            m_Disposables.Dispose();
            base.OnDestroy();
        }

        // Флаг «скован» восстановлен из сейва до первого кадра: сразу на коленях, лебёдки прицепятся сами (IsBoundForever).
        private void CheckBoundAfterLoad()
        {
            if (!m_Mind.Story.IsBound)
            {
                return;
            }

            var kneelPoint = m_KneelPoint != null ? m_KneelPoint : m_HoldPoint;

            if (kneelPoint != null)
            {
                var agent = Blackboard.Agent;
                var rotation = Quaternion.Euler(0f, kneelPoint.eulerAngles.y, 0f);

                if (agent != null && agent.isActiveAndEnabled && agent.isOnNavMesh)
                {
                    agent.Warp(kneelPoint.position);
                }

                transform.SetPositionAndRotation(kneelPoint.position, rotation);
            }

            m_Mind.Bonds.MarkForever();
            Npc.LogDebug("после загрузки: скован - на коленях");
            Npc.ForceState(NpcStateId.Kneel);
        }

        // На привязи корень не уходит за край (его не утащили бы и штатные состояния). Пока идёт убийство - не трогаем.
        private void KeepOnLeash()
        {
            var agent = Blackboard.Agent;

            if (Npc.IsPlayerCaptured || !NpcNavigation.IsReady(agent) || !m_Mind.Bonds.TryGetLeash(out _, out _))
            {
                return;
            }

            if (m_Mind.Bonds.Room(transform.position) >= -LeashSnapTolerance)
            {
                return;
            }

            var edge = m_Mind.Bonds.Clamp(transform.position);

            if (NavMesh.SamplePosition(edge, out var hit, NavMeshSnapDistance, agent.areaMask))
            {
                agent.Warp(hit.position);
            }
        }

        private bool CanBeSnared()
        {
            return m_Mind != null && Npc.IsInitialized && !Npc.IsPlayerCaptured && !m_Mind.Bonds.IsKneeling;
        }

        private bool IsPlayerOut()
        {
            return (m_Hiding != null && m_Hiding.IsHidden.CurrentValue) || (m_Capture != null && m_Capture.IsCaptured)
                                                                     || (m_ControlTaken != null && m_ControlTaken.IsMet);
        }

        private bool IsInHuntArea(Vector3 point)
        {
            return m_HuntArea == null || m_HuntArea.ContainsFloorPoint(point);
        }

        private bool CanHearPlayerAt(Vector3 point)
        {
            return !IsPlayerOut() && m_Mind.Story.IsHuntAllowed && IsInHuntArea(point);
        }

        private IReadOnlyList<ILabNoise> CollectNoises()
        {
            var noises = new List<ILabNoise>();

            foreach (var behaviour in m_Noises)
            {
                if (behaviour is ILabNoise noise)
                {
                    noises.Add(noise);
                }
            }

            if (noises.Count > 0)
            {
                return noises;
            }

            foreach (var behaviour in FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (behaviour is ILabNoise noise)
                {
                    noises.Add(noise);
                }
            }

            return noises;
        }

        private Transform FindPoint(string pointName)
        {
            if (string.IsNullOrEmpty(pointName))
            {
                return null;
            }

            foreach (var child in GetComponentsInChildren<Transform>(true))
            {
                if (child.name == pointName)
                {
                    return child;
                }
            }

            Debug.LogWarning($"[NPC] '{name}': у ChainedSuit нет точки '{pointName}' в модели - цепь цепляется к корню.", this);
            return null;
        }
    }
}
