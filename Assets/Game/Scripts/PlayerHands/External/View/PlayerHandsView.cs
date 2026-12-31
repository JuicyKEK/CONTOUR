using Game.Scripts.Contracts;
using Game.Scripts.PlayerHands.Runtime.Core;
using Game.Scripts.PlayerHands.Runtime.Data;
using Game.Scripts.PlayerHands.Runtime.Interfaces;
using JuicyDI.Attributes;
using UnityEngine;

namespace Game.Scripts.PlayerHands.View
{
    /// <summary>
    /// Руки игрока перед камерой, когда он берётся за предмет: сами появляются снизу кадра, тянутся к точкам хвата, держатся за
    /// них, пока предмет движется, и уходят вниз. Вешается на модель рук (скелет Player*, поза привязки); модель стоит в
    /// мире, кости ставятся от камеры. Рисует в LateUpdate после Cinemachine (порядок 100) и видов, которые двигают части в
    /// LateUpdate: камера и предмет уже стоят на местах этого кадра.
    /// </summary>
    [JDIMonoController]
    [DefaultExecutionOrder(120)]
    public class PlayerHandsView : MonoBehaviour, IPlayerHands
    {
        /// <summary>Насколько плечо в стороне от глаз, м.</summary>
        public const float ShoulderSide = 0.185f;
        /// <summary>То же, когда толкают плечом, м: тело развёрнуто боком, и плечо ближе к голове.</summary>
        public const float LeanShoulderSide = 0.12f;

        // Плечо от глаз: вбок, вниз, назад.
        private static readonly Vector3 s_Shoulder = new(ShoulderSide, -0.235f, -0.06f);
        private static readonly Vector3 s_LeanShoulder = new(LeanShoulderSide, s_Shoulder.y, s_Shoulder.z);
        private static readonly Vector3 s_ElbowPole = new(0.8f, -0.9f, 0f);
        // Где локоть примерно окажется: по нему кисть доворачивается к предплечью.
        private static readonly Vector3 s_ElbowHint = new(0.3f, -0.42f, 0.05f);
        // Рука, которой ничего не делают: внизу, за кадром.
        private static readonly Vector3 s_RestWrist = new(0.24f, -0.46f, 0.24f);
        private static readonly Quaternion s_RestHand = Quaternion.LookRotation(new Vector3(0f, 0.25f, 1f), Vector3.up);
        // Рука подходит к предмету со стороны ладони, а не сквозь него.
        private const float ApproachHeight = 0.07f;
        private const float MinReachShare = 0.35f;
        private const float FullReachDistance = 0.45f;
        private const float TremorRate = 11f;

        private sealed class Hand
        {
            public PlayerArm Arm;
            public float Sign;
            public HandsGrasp Grasp;
            public HandGrip Grip;
            public bool IsVisible;
            public bool IsSlipping;
            public float Time;
            public float Duration;
            // Рука в осях камеры: сейчас и там, откуда пошла.
            public ArmPose Pose;
            public HandShape Shape;
            public ArmPose FromPose;
            public HandShape FromShape;
            // За точку ещё не взялись: где плечо, известно только в LateUpdate.
            public bool IsStarting;
        }

        [Inject] private IPlayerCapture m_PlayerCapture;

        [Tooltip("Модель рук. Пусто - ищется внутри.")]
        [SerializeField] private SkinnedMeshRenderer m_Renderer;

        [Header("Время, с")]
        [Tooltip("За сколько рука появляется и дотягивается до предмета.")]
        [SerializeField, Range(0.05f, 0.6f)] private float m_ReachTime = 0.24f;
        [Tooltip("За сколько рука уходит из кадра.")]
        [SerializeField, Range(0.05f, 0.6f)] private float m_LeaveTime = 0.22f;
        [Tooltip("За сколько ладони срываются с упавшего предмета и уходят из кадра.")]
        [SerializeField, Range(0.1f, 1.5f)] private float m_SlipTime = 0.6f;

        [Header("Движение")]
        [Tooltip("Насколько ладони проваливаются вперёд, срываясь с предмета, м.")]
        [SerializeField, Range(0f, 0.4f)] private float m_SlipDistance = 0.18f;
        [Tooltip("Дрожь локтя при полном усилии, м.")]
        [SerializeField, Range(0f, 0.05f)] private float m_ElbowTremor = 0.014f;
        [Tooltip("Дрожь кисти при полном усилии, градусы.")]
        [SerializeField, Range(0f, 5f)] private float m_HandTremor = 1.2f;

        [Header("Толкает плечом")]
        [Tooltip("За сколько секунд плечо прижимается к предмету. Столько же, сколько игрок к нему подступает " +
                 "(InteractionHoldStepUpView): быстрее - рука видна впереди игрока.")]
        [SerializeField, Range(0.05f, 1.5f)] private float m_LeanTime = 0.5f;
        [Tooltip("Толщина наплечника, м: на столько плечевой сустав не доходит до точки, к которой прижато плечо.")]
        [SerializeField, Range(0f, 0.2f)] private float m_ShoulderThickness = 0.09f;
        [Tooltip("Насколько плечо подаётся к предмету от своего обычного места, м. Предмет дальше - плечо до него не достаёт " +
                 "и остаётся при игроке, рука не вытягивается.")]
        [SerializeField, Range(0f, 1f)] private float m_ShoulderReach = 0.7f;
        [Tooltip("Где запястье согнутой руки, от глаз, м: x - в сторону этой руки, y - вверх, z - вперёд. За кивком головы не идёт.")]
        [SerializeField] private Vector3 m_FoldedWrist = new(0.05f, -0.33f, 0.32f);
        [Tooltip("Куда смотрит её локоть: точка от глаз, м, оси те же. Сам локоть встаёт в эту сторону на длину руки.")]
        [SerializeField] private Vector3 m_FoldedElbow = new(0.45f, -0.55f, 0.3f);
        [Tooltip("Как повёрнута её кисть, градусы: 0 - пальцы вперёд, тыльная сторона вверх. Для правой руки, левая - зеркально.")]
        [SerializeField] private Vector3 m_FoldedHand = new(-40f, -75f, -45f);

        [Header("Позы пальцев")]
        [SerializeField] private HandShape m_Open = new(0.2f, 0.22f, 0.26f, 0.3f, 0.2f, 0f, 10f, 2f, new Vector3(0f, -0.02f, 0.09f));
        [SerializeField] private HandShape m_Fist = new(0.66f, 0.66f, 0.68f, 0.72f, 0.55f, 80f, 62f, 0f, new Vector3(0f, -0.047f, 0.088f));
        [SerializeField] private HandShape m_Palm = new(0.06f, 0.05f, 0.07f, 0.1f, 0.1f, -10f, 0f, 5f, new Vector3(0f, -0.02f, 0.08f));
        [SerializeField] private HandShape m_Point = new(0f, 0.95f, 1f, 1f, 0.75f, 60f, 28f, 0f, new Vector3(0.013f, -0.004f, 0.192f));
        [SerializeField] private HandShape m_Pinch = new(0.46f, 0.52f, 0.64f, 0.76f, 0.25f, 35f, 4f, 0f, new Vector3(0.008f, -0.062f, 0.135f));
        [Tooltip("Пустой кулак: рука, которая толкает плечом. Места касания у него нет.")]
        [SerializeField] private HandShape m_Clenched = new(0.95f, 1f, 1f, 1f, 0.75f, 60f, 28f, 0f, Vector3.zero);

        private readonly Hand[] m_Hands = new Hand[2];
        private Camera m_Camera;
        private bool m_IsReady;

        private void Awake()
        {
            if (m_Renderer == null)
            {
                m_Renderer = GetComponentInChildren<SkinnedMeshRenderer>(true);
            }

            m_IsReady = m_Renderer != null;

            for (int i = 0; i < m_Hands.Length; i++)
            {
                var hand = new Hand { Arm = new PlayerArm(transform, (HandSide)i), Sign = i == (int)HandSide.Right ? 1f : -1f };
                m_Hands[i] = hand;
                m_IsReady &= hand.Arm.IsReady;
                Rest(hand);
            }

            if (!m_IsReady)
            {
                Debug.LogWarning($"[{nameof(PlayerHandsView)}] {name}: нет модели рук или не все кости Player*.", this);
            }

            if (m_Renderer != null)
            {
                m_Renderer.enabled = false;
            }
        }

        public bool Take(HandsGrasp grasp)
        {
            if (!m_IsReady || !isActiveAndEnabled || m_PlayerCapture.IsCaptured)
            {
                return false;
            }

            foreach (var grip in grasp.Grips)
            {
                var hand = m_Hands[(int)grip.Side];

                // Эта рука уже тянется сюда или держится.
                if (hand.Grasp == grasp)
                {
                    return true;
                }

                if (hand.Grasp != null && hand.Grasp != grasp)
                {
                    Release(hand.Grasp);
                }

                StartMove(hand, grip.Kind == HandGripKind.Shoulder ? m_LeanTime : m_ReachTime);
                hand.Grasp = grasp;
                hand.Grip = grip;
                hand.IsVisible = true;
                hand.IsStarting = true;
            }

            grasp.SetPhase(HandsGraspPhase.Reaching);
            return true;
        }

        public void Release(HandsGrasp grasp, bool isSlipping = false)
        {
            bool isHeld = false;

            foreach (var hand in m_Hands)
            {
                if (hand != null && hand.Grasp == grasp)
                {
                    isHeld = true;
                    Leave(hand, isSlipping);
                }
            }

            if (isHeld)
            {
                grasp.SetPhase(HandsGraspPhase.Free);
            }
        }

        private void LateUpdate()
        {
            if (!m_IsReady || (!m_Hands[0].IsVisible && !m_Hands[1].IsVisible))
            {
                return;
            }

            if (m_Camera == null)
            {
                m_Camera = Camera.main;
            }

            // Схвачен - в кадре уже руки из анимации монстра.
            if (m_Camera == null || m_PlayerCapture.IsCaptured)
            {
                HideAll();
                return;
            }

            Vector3 eye = m_Camera.transform.position;
            Vector3 angles = m_Camera.transform.eulerAngles;
            // Наклон головы вбок руки не поворачивает.
            Quaternion view = Quaternion.Euler(angles.x, angles.y, 0f);

            foreach (var hand in m_Hands)
            {
                Step(hand, eye, view, Time.deltaTime);
            }

            m_Renderer.enabled = m_Hands[0].IsVisible || m_Hands[1].IsVisible;
        }

        private void Step(Hand hand, Vector3 eye, Quaternion view, float deltaTime)
        {
            float effort = 0f;

            if (hand.Grasp != null && hand.Grip == null)
            {
                // Предмет удалили вместе со сценой.
                Release(hand.Grasp);
            }

            if (hand.Grasp != null)
            {
                effort = hand.Grasp.Effort;
                Reach(hand, eye, view, deltaTime);
            }
            else if (hand.IsVisible)
            {
                StepLeave(hand, deltaTime);
            }

            Vector3 wrist = eye + view * hand.Pose.Wrist;
            Quaternion rotation = view * hand.Pose.Rotation;
            Vector3 shoulder = eye + view * hand.Pose.Shoulder;
            Vector3 pole = view * hand.Pose.Pole;

            if (effort > 0f)
            {
                float seed = hand.Sign * 7.3f;
                pole += view * new Vector3(Tremor(seed), Tremor(seed + 31f), 0f) * (effort * m_ElbowTremor * 8f);
                rotation *= Quaternion.Euler(Tremor(seed + 57f) * effort * m_HandTremor, Tremor(seed + 83f) * effort * m_HandTremor, 0f);
            }

            hand.Arm.Solve(shoulder, wrist, rotation, pole, view * Vector3.down);
            hand.Arm.SetFingers(hand.Shape);
        }

        private void Reach(Hand hand, Vector3 eye, Quaternion view, float deltaTime)
        {
            if (hand.IsStarting)
            {
                hand.IsStarting = false;
                hand.Grip.Begin(eye + view * Mirror(hand.Grip.Kind == HandGripKind.Shoulder ? s_LeanShoulder : s_Shoulder, hand.Sign));
            }

            hand.Time += deltaTime;
            float progress = Mathf.Clamp01(hand.Time / hand.Duration);
            float move = Mathf.SmoothStep(0f, 1f, progress);
            // Пальцы сжимаются, когда рука уже почти у предмета.
            float close = Mathf.InverseLerp(0.55f, 1f, progress);

            var target = hand.Grip.Evaluate(eye + view * Mirror(s_ElbowHint, hand.Sign), deltaTime);
            ref readonly var shape = ref GetShape(hand.Grip.Kind);
            var pose = hand.Grip.Kind == HandGripKind.Shoulder
                ? GetLeanPose(hand, target, eye, view)
                : GetHoldPose(hand, target, shape.Contact, ApproachHeight * (1f - move), eye, view);

            hand.Pose = ArmPose.Lerp(hand.FromPose, pose, move);
            hand.Shape = HandShape.Lerp(HandShape.Lerp(hand.FromShape, m_Open, move), shape, close * (1f - target.Open));

            if (progress >= 1f && hand.Grasp.Phase.CurrentValue == HandsGraspPhase.Reaching)
            {
                hand.Grasp.SetPhase(HandsGraspPhase.Touching);
            }
        }

        /// <summary>
        /// Кисть на предмете, плечо на своём обычном месте.
        /// </summary>
        private static ArmPose GetHoldPose(Hand hand, in HandTarget target, Vector3 contact, float lift, Vector3 eye, Quaternion view)
        {
            contact.x *= hand.Arm.ThumbSign;
            Vector3 wrist = target.Position + target.Rotation * (Vector3.up * lift - contact);
            Quaternion toView = Quaternion.Inverse(view);
            return new ArmPose(Mirror(s_Shoulder, hand.Sign), Mirror(s_ElbowPole, hand.Sign), toView * (wrist - eye), toView * target.Rotation);
        }

        /// <summary>
        /// Плечо прижато к предмету, рука согнута перед грудью.
        /// </summary>
        private ArmPose GetLeanPose(Hand hand, in HandTarget target, Vector3 eye, Quaternion view)
        {
            // Плечи и грудь идут за поворотом головы, но не за кивком.
            Quaternion chest = Quaternion.Euler(0f, view.eulerAngles.y, 0f);
            Vector3 rest = eye + chest * Mirror(s_Shoulder, hand.Sign);
            Vector3 pressed = target.Position + target.Rotation * (Vector3.up * m_ShoulderThickness);
            Vector3 shoulder = rest + Vector3.ClampMagnitude(pressed - rest, m_ShoulderReach);
            // Плечо здесь на виду: чтобы оно не вытянулось, запястье не дальше, чем достаёт рука.
            Vector3 folded = eye + chest * Mirror(m_FoldedWrist, hand.Sign);
            Vector3 wrist = shoulder + Vector3.ClampMagnitude(folded - shoulder, hand.Arm.Reach);
            // Длина - как у обычного направления локтя: от неё зависит, как сильно он дрожит.
            Vector3 pole = (eye + chest * Mirror(m_FoldedElbow, hand.Sign) - shoulder).normalized * s_ElbowPole.magnitude;
            Quaternion rotation = chest * Quaternion.Euler(m_FoldedHand.x, m_FoldedHand.y * hand.Sign, m_FoldedHand.z * hand.Sign);
            Quaternion toView = Quaternion.Inverse(view);
            return new ArmPose(toView * (shoulder - eye), toView * pole, toView * (wrist - eye), toView * rotation);
        }

        private void StepLeave(Hand hand, float deltaTime)
        {
            hand.Time += deltaTime;
            float progress = Mathf.Clamp01(hand.Time / hand.Duration);
            // Сорвавшиеся ладони сначала проваливаются за предметом, потом уходят вниз. Плечо, если упиралось, - сразу назад.
            float back = Mathf.SmoothStep(0f, 1f, progress);
            float move = hand.IsSlipping ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.3f, 1f, progress)) : back;
            float slip = hand.IsSlipping ? Mathf.Sin(Mathf.Min(1f, progress * 1.4f) * Mathf.PI) * m_SlipDistance : 0f;

            var rest = GetRestPose(hand.Sign);

            hand.Pose = new ArmPose(
                Vector3.Lerp(hand.FromPose.Shoulder, rest.Shoulder, back),
                Vector3.Lerp(hand.FromPose.Pole, rest.Pole, back),
                Vector3.Lerp(hand.FromPose.Wrist, rest.Wrist, move) + new Vector3(0f, -0.25f, 1f) * slip,
                Quaternion.Slerp(hand.FromPose.Rotation, rest.Rotation, move));
            hand.Shape = HandShape.Lerp(hand.FromShape, m_Open, Mathf.Clamp01(progress * 3f));

            if (progress >= 1f)
            {
                Rest(hand);
            }
        }

        private void Leave(Hand hand, bool isSlipping)
        {
            StartMove(hand, isSlipping ? m_SlipTime : m_LeaveTime);
            hand.IsSlipping = isSlipping;
            hand.Grasp = null;
            hand.Grip = null;
        }

        /// <summary>
        /// Дальше рука идёт с того места, где она сейчас: близко - быстрее.
        /// </summary>
        private void StartMove(Hand hand, float duration)
        {
            float path = Vector3.Distance(hand.Pose.Wrist, Mirror(s_RestWrist, hand.Sign));
            hand.FromPose = hand.Pose;
            hand.FromShape = hand.Shape;
            hand.Time = 0f;
            // Рука уже в кадре (следующая кнопка) - ей ближе, чем снизу.
            hand.Duration = hand.Grasp == null && hand.IsVisible
                ? duration * Mathf.Lerp(1f, MinReachShare, path / FullReachDistance)
                : duration;
            hand.IsSlipping = false;
        }

        private void Rest(Hand hand)
        {
            hand.Grasp = null;
            hand.Grip = null;
            hand.IsVisible = false;
            hand.IsSlipping = false;
            hand.Pose = GetRestPose(hand.Sign);
            hand.Shape = m_Open;
        }

        private void HideAll()
        {
            foreach (var hand in m_Hands)
            {
                var grasp = hand.Grasp;
                Rest(hand);
                grasp?.SetPhase(HandsGraspPhase.Free);
            }

            m_Renderer.enabled = false;
        }

        private ref readonly HandShape GetShape(HandGripKind kind)
        {
            switch (kind)
            {
                case HandGripKind.Palm:
                    return ref m_Palm;
                case HandGripKind.Point:
                    return ref m_Point;
                case HandGripKind.Pinch:
                    return ref m_Pinch;
                case HandGripKind.Shoulder:
                    return ref m_Clenched;
                default:
                    return ref m_Fist;
            }
        }

        private static ArmPose GetRestPose(float sign)
        {
            return new ArmPose(Mirror(s_Shoulder, sign), Mirror(s_ElbowPole, sign), Mirror(s_RestWrist, sign), s_RestHand);
        }

        private static Vector3 Mirror(Vector3 point, float sign)
        {
            return new Vector3(point.x * sign, point.y, point.z);
        }

        private static float Tremor(float seed)
        {
            return Mathf.PerlinNoise(Time.time * TremorRate, seed) * 2f - 1f;
        }
    }
}