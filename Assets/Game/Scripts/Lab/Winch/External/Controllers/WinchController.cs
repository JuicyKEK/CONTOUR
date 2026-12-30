using System;
using Game.Scripts.InteractionObjects.Controllers;
using Game.Scripts.Lab.Runtime.Data;
using Game.Scripts.Lab.Runtime.Interfaces;
using GBS;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.Lab.Controllers
{
    /// <summary>
    /// Лебёдка с зажимом (зал поимки лаборатории). Ход:
    ///  1. На стопоре (Locked): ни рукоять, ни рычаг не работают, пока не поднят флаг сюжета Unlocked Flag (его ставит граф, когда
    ///     игрок ввёл код пультовой) или не вызван Unlock() (реакция сцены). Флаг один на все лебёдки зала.
    ///  2. Заводят удержанием E на рукояти (InteractionHold на объекте рукояти, сколько секунд - его Hold Duration); пока крутят,
    ///     лебёдка шумит - монстр (ILabNoise) идёт на шум к точке Noise Point.
    ///  3. Заведена - E на рычаге (WinchLever) стреляет зажимом. Цель (IWinchTarget) в круге (объект Circle, радиус в настройках) и
    ///     её можно взять - зажим летит в точку на теле и держит; иначе промах: зажим падает в круг, цепь сматывается (шумит), и
    ///     лебёдку заводят снова. Стопор при этом снимать не надо.
    ///  4. Держит, пока цель не вырвалась (IWinchHold.Release) - тогда цепь сматывается, как после промаха.
    ///  5. Цель скована навсегда (IsBoundForever, в том числе после загрузки) - лебёдка сразу держит её, без звука и сигналов.
    /// Длина цепи - от выхода цепи (Chain Exit) до точки на теле в миг захвата плюс запас из настроек.
    /// Что брать (любую руку, левую, правую, шею) - Catches; можно ли взять сейчас (шею - только при двух скованных руках), решает
    /// цель. Сигналы наружу (поймана рука, скован полностью) даёт цель; у лебёдки свои сигналы - необязательные.
    /// Вид (барабан, рукоять, рычаг, зажим, цепь, круг, звуки) - WinchView на том же объекте; модель меняется без кода.
    /// </summary>
    [JDIMonoController]
    public class WinchController : MonoBehaviour, ISequence, IUpdateSequence, ILabNoise, IWinchHold
    {
        // Зажим выше пола в центре круга при промахе, м.
        private const float MissPointLift = 0.05f;
        // Высота дуги полёта зажима, доля пути.
        private const float FlightArc = 0.08f;
        // Цель выше или ниже центра круга больше чем на столько метров - не в круге (другой этаж, лестница).
        private const float CircleHeightTolerance = 1.5f;

        [Tooltip("Числа лебёдки: круг, полёт зажима, сматывание, запас цепи, шум, вид, звуки.")]
        [SerializeField] private WinchSettingsSO m_Settings;
        [Tooltip("Что берёт зажим этой лебёдки. Руки - «Любую свободную руку» (зажим летит в ближнюю к лебёдке), шея - «Шею».")]
        [SerializeField] private WinchCatch m_Catches = WinchCatch.AnyHand;
        [Tooltip("Кого берёт (IWinchTarget, ChainedSuitBehaviour). Пусто - первый такой в сцене лебёдки, нет там - в любой сцене.")]
        [SerializeField] private MonoBehaviour m_Target;
        [Tooltip("Рукоять: InteractionHold на объекте с коллайдером. Пусто - в детях.")]
        [SerializeField] private InteractionHold m_Crank;
        [Tooltip("Рычаг: WinchLever на объекте с коллайдером. Пусто - в детях.")]
        [SerializeField] private WinchLever m_Lever;
        [Tooltip("Откуда выходит цепь: от неё считается длина цепи и привязь. Пусто - сама лебёдка.")]
        [SerializeField] private Transform m_ChainExit;
        [Tooltip("Где центр захвата зажима в покое: отсюда зажим вылетает и сюда возвращается. Пусто - выход цепи.")]
        [SerializeField] private Transform m_ClampHome;
        [Tooltip("Центр круга на полу: монстр в круге - зажим держит. Двигать объект Circle, радиус - в настройках.")]
        [SerializeField] private Transform m_Circle;
        [Tooltip("Куда идёт монстр, услышав лебёдку. Пусто - центр круга.")]
        [SerializeField] private Transform m_NoisePoint;

        [Header("Сюжет (GBS)")]
        [Tooltip("Стопор снят (ставит граф: код пультовой). Пусто - стопор снимается только вызовом Unlock().")]
        [SerializeField, StoryKey(StoryKeyKind.Flag)] private string m_UnlockedFlag = "Lab/Winches/Unlocked";
        [Tooltip("Стопора нет с самого начала (для проверки без графа).")]
        [SerializeField] private bool m_UnlockedOnStart;
        [Tooltip("Необязательно: сигнал, когда зажим этой лебёдки защёлкнулся. Пусто - без сигнала.")]
        [SerializeField, StoryKey(StoryKeyKind.Signal)] private string m_CaughtSignal;
        [Tooltip("Необязательно: сигнал, когда зажим этой лебёдки промахнулся. Пусто - без сигнала.")]
        [SerializeField, StoryKey(StoryKeyKind.Signal)] private string m_MissedSignal;

        private readonly ReactiveProperty<WinchStage> m_Stage = new(WinchStage.Locked);
        private IWinchTarget m_ResolvedTarget;
        private float m_NextTargetSearch;
        private Collider m_CrankCollider;
        private Collider m_LeverCollider;
        private bool m_IsUnlockedByCall;
        private float m_StageTime;
        private Transform m_AimPoint;
        private Vector3 m_ClampFrom;
        private Vector3 m_ClampPosition;
        private Vector3 m_ReelFrom;
        private float m_ReelDelay;
        private Transform m_HeldPoint;
        private float m_ChainLength;
        private float m_FlightSeconds = 0.3f;
        private IWinchTarget m_HeldTarget;
        private float m_FireNoiseUntil = -1f;
        private bool m_IsStarted;

        /// <summary>Где лебёдка в своём ходе.</summary>
        public ReadOnlyReactiveProperty<WinchStage> Stage => m_Stage;
        public WinchSettingsSO Settings => m_Settings;
        public WinchCatch Catches => m_Catches;
        public InteractionHold Crank => m_Crank;
        public WinchLever Lever => m_Lever;
        public Transform ChainExit => m_ChainExit != null ? m_ChainExit : transform;
        public Transform Circle => m_Circle != null ? m_Circle : transform;

        /// <summary>Где зажим сейчас (мир). В покое - на выходе цепи.</summary>
        public Vector3 ClampPosition => m_Stage.Value == WinchStage.Holding && m_HeldPoint != null ? m_HeldPoint.position : m_ClampPosition;

        /// <summary>Цепь вне лебёдки: зажим летит, держит или цепь сматывается.</summary>
        public bool IsChainOut => m_Stage.Value is WinchStage.Firing or WinchStage.Holding or WinchStage.Reeling;

        /// <summary>Точка на теле, за которую держит цепь (null - не держит).</summary>
        public Transform HeldPoint => m_Stage.Value == WinchStage.Holding ? m_HeldPoint : null;

        /// <summary>Сколько завода осталось на барабане (0..1): завод - по рукояти, сматывание - убывает.</summary>
        public float DrumProgress
        {
            get
            {
                if (m_Stage.Value == WinchStage.Reeling)
                {
                    return 1f - ReelProgress;
                }

                return m_Crank != null && m_Crank.HoldProgress != null ? m_Crank.HoldProgress.CurrentValue : 0f;
            }
        }

        /// <summary>Стопор снят.</summary>
        public bool IsUnlocked => m_UnlockedOnStart || m_IsUnlockedByCall || Flag(m_UnlockedFlag);

        public Vector3 Anchor => ChainExit.position;
        public Vector3 ClampHome => m_ClampHome != null ? m_ClampHome.position : Anchor;
        public float ChainLength => m_ChainLength;

        /// <summary>Держит цель, и цепь должна быть тугой (решает цель): вид выбирает слабину, цепь прямая.</summary>
        public bool IsTaut => m_Stage.Value == WinchStage.Holding && m_HeldTarget != null && m_HeldTarget.IsTaut(this);

        /// <summary>Держит цель, и она сама задаёт поворот зажима (манжета по предплечью).</summary>
        public bool TryGetGripRotation(out Quaternion rotation)
        {
            rotation = Quaternion.identity;
            return m_Stage.Value == WinchStage.Holding && m_HeldTarget != null && m_HeldTarget.TryGetGripRotation(this, out rotation);
        }

        public Vector3 Position => (m_NoisePoint != null ? m_NoisePoint : Circle).position;

        public float Radius
        {
            get
            {
                if (m_Settings == null || !isActiveAndEnabled)
                {
                    return 0f;
                }

                switch (m_Stage.Value)
                {
                    case WinchStage.Winding:
                        return m_Settings.WindNoiseRadius;
                    case WinchStage.Reeling when m_StageTime >= m_ReelDelay:
                        return m_Settings.ReelNoiseRadius;
                }

                return Time.time < m_FireNoiseUntil ? m_Settings.FireNoiseRadius : 0f;
            }
        }

        public bool IsSounding => Radius > 0f;

        /// <summary>Рычаг дёрнули: зажим полетел.</summary>
        public event Action Fired;

        /// <summary>Зажим защёлкнулся на оковах.</summary>
        public event Action Caught;

        /// <summary>Промах: зажим упал в круг.</summary>
        public event Action Missed;

        private float ReelProgress => m_Settings == null ? 1f : Mathf.Clamp01((m_StageTime - m_ReelDelay) / m_Settings.ReelSeconds);

        public void MethodInit()
        {
            if (m_Crank == null)
            {
                m_Crank = GetComponentInChildren<InteractionHold>(true);
            }

            if (m_Lever == null)
            {
                m_Lever = GetComponentInChildren<WinchLever>(true);
            }

            m_CrankCollider = m_Crank != null ? m_Crank.GetComponent<Collider>() : null;
            m_LeverCollider = m_Lever != null ? m_Lever.GetComponent<Collider>() : null;
            m_ClampPosition = ClampHome;
        }

        public void MethodStart()
        {
            if (m_Settings == null)
            {
                Debug.LogError($"[Winch] '{name}': не заданы настройки (WinchSettingsSO) - лебёдка не работает.", this);
            }

            if (m_Crank == null || m_Lever == null)
            {
                Debug.LogError($"[Winch] '{name}': нет рукояти (InteractionHold) или рычага (WinchLever) в детях.", this);
            }

            if (m_Lever != null)
            {
                m_Lever.Pulled += Fire;
            }

            m_IsStarted = true;
            SetStage(IsUnlocked ? WinchStage.Slack : WinchStage.Locked);
        }

        public void CustomUpdate()
        {
            if (!m_IsStarted || m_Settings == null)
            {
                return;
            }

            m_StageTime += Time.deltaTime;
            TryRestoreHold();

            switch (m_Stage.Value)
            {
                case WinchStage.Locked:
                    if (IsUnlocked)
                    {
                        SetStage(IsWound ? WinchStage.Ready : WinchStage.Slack);
                    }

                    break;

                case WinchStage.Slack:
                case WinchStage.Winding:
                    if (!IsUnlocked)
                    {
                        SetStage(WinchStage.Locked);
                    }
                    else if (IsWound)
                    {
                        SetStage(WinchStage.Ready);
                    }
                    else
                    {
                        bool isHolding = m_Crank.IsHolding.CurrentValue;
                        SetStage(isHolding ? WinchStage.Winding : WinchStage.Slack);
                    }

                    break;

                case WinchStage.Ready:
                    if (!IsUnlocked)
                    {
                        SetStage(WinchStage.Locked);
                    }

                    break;

                case WinchStage.Firing:
                    TickFiring();
                    break;

                case WinchStage.Holding:
                    if (m_HeldPoint == null)
                    {
                        StartReel(0f);
                    }

                    break;

                case WinchStage.Reeling:
                    TickReeling();
                    break;
            }
        }

        /// <summary>Снять стопор (реакция сцены). Флаг Unlocked Flag тоже поднимается - снятый стопор переживёт сохранение.</summary>
        public void Unlock()
        {
            m_IsUnlockedByCall = true;
            StorySignals.SetFlag(m_UnlockedFlag, true);
        }

        /// <summary>Выстрелить зажимом (рычаг). Только у заведённой лебёдки.</summary>
        public void Fire()
        {
            if (m_Stage.Value != WinchStage.Ready || m_Settings == null)
            {
                return;
            }

            var target = ResolveTarget();
            m_AimPoint = target != null && IsInCircle(target.Position) ? target.GetSnarePoint(m_Catches, Anchor) : null;
            m_ClampFrom = ClampHome;
            m_ClampPosition = m_ClampFrom;
            var to = m_AimPoint != null ? m_AimPoint.position : Circle.position;
            m_FlightSeconds = FlightSeconds(Vector3.Distance(m_ClampFrom, to));
            m_FireNoiseUntil = Time.time + m_Settings.FireNoiseSeconds;
            SetStage(WinchStage.Firing);
            Fired?.Invoke();
        }

        public void Release()
        {
            if (m_Stage.Value == WinchStage.Holding)
            {
                StartReel(0f);
            }
        }

        /// <summary>Корень цели в круге: по полу не дальше радиуса, по высоте - на том же полу.</summary>
        public bool IsInCircle(Vector3 position)
        {
            if (m_Settings == null)
            {
                return false;
            }

            var offset = position - Circle.position;

            if (Mathf.Abs(offset.y) > CircleHeightTolerance)
            {
                return false;
            }

            offset.y = 0f;
            return offset.sqrMagnitude <= m_Settings.CircleRadius * m_Settings.CircleRadius;
        }

        private bool IsWound => m_Crank != null && m_Crank.IsCompleted != null && m_Crank.IsCompleted.CurrentValue;

        private void OnDestroy()
        {
            if (m_Lever != null)
            {
                m_Lever.Pulled -= Fire;
            }

            m_Stage.Dispose();
        }

        private void TickFiring()
        {
            float t = Mathf.Clamp01(m_StageTime / m_FlightSeconds);
            var missPoint = Circle.position + Vector3.up * MissPointLift;
            var destination = m_AimPoint != null ? m_AimPoint.position : missPoint;
            float length = Vector3.Distance(m_ClampFrom, destination);
            m_ClampPosition = Vector3.Lerp(m_ClampFrom, destination, t) + Vector3.up * (Mathf.Sin(t * Mathf.PI) * length * FlightArc);

            if (t < 1f)
            {
                return;
            }

            var target = ResolveTarget();

            if (m_AimPoint != null && target != null)
            {
                m_ChainLength = HoldLength(m_AimPoint.position);

                if (target.TrySnare(m_Catches, this, out var point) && point != null)
                {
                    m_HeldPoint = point;
                    m_HeldTarget = target;
                    SetStage(WinchStage.Holding);
                    StorySignals.Raise(m_CaughtSignal);
                    Caught?.Invoke();
                    return;
                }
            }

            // Промах: зажим падает в круг, цепь сматывается.
            m_ClampPosition = missPoint;
            StorySignals.Raise(m_MissedSignal);
            Missed?.Invoke();
            StartReel(m_Settings.MissLieSeconds);
        }

        private void StartReel(float delay)
        {
            m_ReelFrom = ClampPosition;
            m_ClampPosition = m_ReelFrom;
            m_ReelDelay = delay;
            m_HeldPoint = null;
            m_HeldTarget = null;
            m_AimPoint = null;
            SetStage(WinchStage.Reeling);
        }

        private void TickReeling()
        {
            if (m_StageTime < m_ReelDelay)
            {
                return;
            }

            float t = ReelProgress;
            m_ClampPosition = Vector3.Lerp(m_ReelFrom, ClampHome, t);

            if (t < 1f)
            {
                return;
            }

            m_ClampPosition = ClampHome;
            m_Crank?.RestoreState(false);
            SetStage(IsUnlocked ? WinchStage.Slack : WinchStage.Locked);
        }

        // Цель скована навсегда (загрузка, шея поймана) - лебёдка, которая её ещё не держит, держит сразу.
        private void TryRestoreHold()
        {
            if (m_Stage.Value is WinchStage.Holding or WinchStage.Firing)
            {
                return;
            }

            var target = ResolveTarget();

            if (target == null || !target.IsBoundForever || !target.TryRestore(m_Catches, this, out var point) || point == null)
            {
                return;
            }

            m_HeldPoint = point;
            m_HeldTarget = target;
            m_ChainLength = HoldLength(point.position);
            m_Crank?.RestoreState(true);
            SetStage(WinchStage.Holding);
        }

        /// <summary>Сколько секунд зажим летит на distance метров.</summary>
        public float FlightSeconds(float distance)
        {
            return m_Settings == null ? 0.3f : Mathf.Max(m_Settings.ClampFlightSeconds, distance / m_Settings.ClampSpeed);
        }

        // Пойманной руке лебёдка отпускает Leash Length; цель дальше (шея в центре зала) - расстояние плюс запас.
        private float HoldLength(Vector3 point)
        {
            return Mathf.Max(m_Settings.LeashLength, Vector3.Distance(Anchor, point) + m_Settings.ChainSlack);
        }

        private void SetStage(WinchStage stage)
        {
            if (m_Stage.Value != stage)
            {
                m_Stage.Value = stage;
                m_StageTime = 0f;
            }

            if (stage != WinchStage.Firing && stage != WinchStage.Reeling && stage != WinchStage.Holding)
            {
                m_ClampPosition = ClampHome;
            }

            if (m_CrankCollider != null)
            {
                m_CrankCollider.enabled = stage is WinchStage.Slack or WinchStage.Winding;
            }

            if (m_LeverCollider != null)
            {
                m_LeverCollider.enabled = stage == WinchStage.Ready;
            }
        }

        private IWinchTarget ResolveTarget()
        {
            if (m_ResolvedTarget != null && (m_ResolvedTarget as MonoBehaviour) != null)
            {
                return m_ResolvedTarget;
            }

            m_ResolvedTarget = m_Target as IWinchTarget;

            if (m_ResolvedTarget != null || Time.time < m_NextTargetSearch)
            {
                return m_ResolvedTarget;
            }

            // Ищем не чаще раза в секунду: цели может ещё не быть на сцене.
            m_NextTargetSearch = Time.time + 1f;
            IWinchTarget other = null;

            foreach (var behaviour in FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (behaviour is not IWinchTarget target)
                {
                    continue;
                }

                if (behaviour.gameObject.scene == gameObject.scene)
                {
                    m_ResolvedTarget = target;
                    return target;
                }

                other ??= target;
            }

            m_ResolvedTarget = other;
            return other;
        }

        private static bool Flag(string key)
        {
            var state = StorySignals.Current;
            return state != null && !string.IsNullOrEmpty(key) && state.GetFlag(key);
        }
    }
}
