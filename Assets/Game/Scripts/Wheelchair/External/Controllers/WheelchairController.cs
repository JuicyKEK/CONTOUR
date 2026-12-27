using System.Threading;
using AZE.AdvancedFirstPerson;
using Cysharp.Threading.Tasks;
using Game.Scripts.Contracts;
using Game.Scripts.InteractionObjects.Interfaces;
using Game.Scripts.Player.Runtime.Interfaces;
using Game.Scripts.Wheelchair.Core;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.Wheelchair.Controllers
{
    /// <summary>
    /// Кресло-каталка с монстром. Игрок сзади или сбоку нажимает E (WheelchairGrabPoint) - его подтягивает к ручкам, он
    /// берётся за них и катит кресло; E ещё раз - отпускает. Монстр схватил игрока, пока тот катит, - кресло сразу
    /// свободно. Пока кресло никто не держит, у монстра в нём есть настроение.
    ///
    /// Здесь - порядок фаз и состояние. Как кресло едет - <see cref="WheelchairMotor"/>, что с игроком -
    /// <see cref="WheelchairPlayerHold"/>, настроение - <see cref="WheelchairTemper"/>; анимации, колёса, звуки и камера -
    /// виды, подписанные на <see cref="IWheelchair"/>. LateUpdate - после аниматора рук и до камеры (CinemachineBrain).
    /// Вешается на корень кресла: оно двигается целиком.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(140)]
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-50)]
    public class WheelchairController : MonoBehaviour, IWheelchair, IPassageBlocker, IPlayerPushTarget, ISequence, IUpdateSequence
    {
        [Inject] private IPlayerCapture m_PlayerCapture;
        [Inject] private IPlayerMoveController m_PlayerMoveController;
        [Inject] private IPlayerPush m_PlayerPush;
        [Inject] private IPlayerLookControl m_PlayerLook;
        [Inject] private IPlayerYawLimit m_PlayerYawLimit;

        [Header("Объекты")]
        [Tooltip("Коробки кресла (не триггеры): ими оно упирается в стены и мебель.")]
        [SerializeField] private BoxCollider[] m_Boxes;
        [Tooltip("Глаза игрока в скелете рук (кость PlayerEye).")]
        [SerializeField] private Transform m_PlayerEyes;
        [Tooltip("Пустой дочерний объект: за ним идёт вид игрока, пока тот берётся за ручки и отпускает.")]
        [SerializeField] private Transform m_ViewPoint;

        [Header("Когда можно взяться")]
        [Tooltip("Игрок не дальше этого от середины кресла, м.")]
        [SerializeField, Min(0f)] private float m_GrabDistance = 2.5f;
        [Tooltip("Насколько сбоку: угол от направления назад, градусы. 90 - ровно сбоку, 180 - с любой стороны.")]
        [SerializeField, Range(0f, 180f)] private float m_GrabAngle = 110f;

        [Header("Клипы, секунды")]
        [Tooltip("Длина клипа Grab.")]
        [SerializeField, Min(0f)] private float m_GrabSeconds = 2f;
        [Tooltip("Длина клипа Release.")]
        [SerializeField, Min(0f)] private float m_ReleaseSeconds = 1.8f;
        [Tooltip("С какой секунды клипа Release игрок снова управляет собой: глаза уже на месте.")]
        [SerializeField, Min(0f)] private float m_ReturnControlAt = 1.35f;

        [SerializeField] private WheelchairHoldSettings m_HoldSettings = new();
        [SerializeField] private WheelchairMotorSettings m_MotorSettings = new();
        [SerializeField] private WheelchairMoodSettings m_MoodSettings = new();

        private readonly ReactiveProperty<WheelchairPhase> m_Phase = new(WheelchairPhase.Free);
        private readonly ReactiveProperty<WheelchairMood> m_Mood = new(WheelchairMood.Calm);
        private readonly ReactiveProperty<bool> m_CanGrab = new(false);
        private readonly ReactiveProperty<bool> m_IsGrabbed = new(false);
        private readonly ReactiveProperty<bool> m_HasPlayer = new(false);
        private readonly Subject<float> m_Bumped = new();
        private PlayerMovementStateMachine m_Player;
        private WheelchairSurroundings m_Surroundings;
        private WheelchairMotor m_Motor;
        private WheelchairPlayerHold m_Hold;
        private WheelchairTemper m_Temper;
        private CancellationTokenSource m_Cancellation;

        public ReadOnlyReactiveProperty<WheelchairPhase> Phase => m_Phase;
        public ReadOnlyReactiveProperty<WheelchairMood> Mood => m_Mood;
        public ReadOnlyReactiveProperty<bool> CanGrab => m_CanGrab;
        public ReadOnlyReactiveProperty<bool> IsGrabbed => m_IsGrabbed;
        public ReadOnlyReactiveProperty<bool> HasPlayer => m_HasPlayer;
        public Observable<float> Bumped => m_Bumped;
        public float PhaseTime { get; private set; }
        public bool IsBlocking => this != null && isActiveAndEnabled;
        public Transform Root => transform;
        public Bounds Footprint { get; private set; }

        private Vector3 StandPoint => new(0f, 0f, m_MotorSettings.StandZ);

        public void MethodInit()
        {
            Footprint = GetFootprint();
        }

        public void MethodStart()
        {
            m_Player = m_PlayerMoveController as PlayerMovementStateMachine;

            if (m_Player == null || m_PlayerEyes == null || m_ViewPoint == null)
            {
                Debug.LogWarning($"[{nameof(WheelchairController)}] {name}: на сцене нет игрока или не назначены Player Eyes и " +
                                 "View Point - взяться за кресло нельзя.", this);
                m_Player = null;
                return;
            }

            m_Temper = new WheelchairTemper(m_MoodSettings);
            var colliders = GetComponentsInChildren<Collider>(true);
            m_Surroundings = new WheelchairSurroundings(transform, m_Boxes, m_Player, StandPoint, m_MotorSettings.ObstacleMask);
            m_Motor = new WheelchairMotor(m_MotorSettings, m_Surroundings);
            m_Hold = new WheelchairPlayerHold(m_HoldSettings, m_Surroundings, transform, colliders, m_PlayerEyes, m_ViewPoint, StandPoint,
                m_Player, m_PlayerCapture, m_PlayerLook, m_PlayerYawLimit);
        }

        public void CustomUpdate()
        {
            if (m_Player == null || !isActiveAndEnabled)
            {
                return;
            }

            // Монстр схватил игрока, пока тот катил.
            if (m_Phase.Value == WheelchairPhase.Pushing && m_PlayerCapture.IsCaptured)
            {
                Abort();
            }

            if (m_Phase.Value == WheelchairPhase.Free)
            {
                UpdateMood(Time.deltaTime);
            }

            m_CanGrab.Value = CanBeGrabbed();
        }

        private void LateUpdate()
        {
            m_Hold?.UpdateView();
        }

        public void Grab()
        {
            if (m_CanGrab.Value && CanBeGrabbed())
            {
                // Створку закрыли прямо на кресло: пока она закрыта, оно не сдвинется.
                if (m_Surroundings.TryFindShutDoor(out var door))
                {
                    door.TryOpenBy(DoorOpenerKind.Human);
                }

                m_Cancellation = new CancellationTokenSource();
                GrabAsync(m_Cancellation.Token).Forget();
            }
        }

        public void Release()
        {
            if (m_Phase.Value != WheelchairPhase.Pushing)
            {
                return;
            }

            if (m_PlayerCapture.IsCaptured)
            {
                Abort();
                return;
            }

            ReleaseAsync(m_Cancellation.Token).Forget();
        }

        #region Катание

        public Vector3 PushStep(Vector2 input, float deltaTime)
        {
            var body = m_Hold.BodyPosition;

            if (m_Phase.Value != WheelchairPhase.Pushing)
            {
                return body;
            }

            if (m_Motor.IsBodyLost(body))
            {
                Abort();
                return body;
            }

            float bump = m_Motor.Step(input, deltaTime, body);
            transform.SetPositionAndRotation(m_Motor.Position, m_Motor.Rotation);
            m_Hold.TurnBody(m_Motor.Turned);

            if (bump > 0f)
            {
                m_Bumped.OnNext(bump);
            }

            return m_Motor.StandPosition;
        }

        public void PushStopped()
        {
            m_Motor.Stop();
        }

        #endregion

        #region Ход

        private async UniTaskVoid GrabAsync(CancellationToken token)
        {
            m_Temper.Reset();
            m_Mood.Value = m_Temper.Mood;
            m_CanGrab.Value = false;
            m_IsGrabbed.Value = true;
            m_HasPlayer.Value = true;
            // Сначала фаза: руки встают на первый кадр, и глаза в них - на своё место.
            SetPhase(WheelchairPhase.Pulling);
            float pullSeconds = m_Hold.Pull();
            m_PlayerPush.BeginPush(this);

            if (!await PlayPhaseAsync(pullSeconds, token))
            {
                return;
            }

            SetPhase(WheelchairPhase.Grabbing);

            if (!await PlayPhaseAsync(m_GrabSeconds, token))
            {
                return;
            }

            if (!m_Motor.Begin(transform.position, transform.rotation))
            {
                Debug.LogWarning($"[{nameof(WheelchairController)}] {name}: под колёсами или под игроком нет ровного пола - кресло " +
                                 "не поедет.", this);
            }

            m_Hold.LetPush();
            SetPhase(WheelchairPhase.Pushing);
        }

        private async UniTaskVoid ReleaseAsync(CancellationToken token)
        {
            m_PlayerPush.EndPush();
            m_IsGrabbed.Value = false;
            SetPhase(WheelchairPhase.Releasing);
            m_Hold.StepBack();

            if (!await PlayPhaseAsync(m_ReturnControlAt, token))
            {
                return;
            }

            m_Hold.LetGo();
            m_HasPlayer.Value = false;

            if (!await PlayPhaseAsync(m_ReleaseSeconds, token))
            {
                return;
            }

            CancelPhases();
            // Игрок ещё рядом - монстр раздражён сразу, а не после кадра спокойствия.
            UpdateMood(0f);
            SetPhase(WheelchairPhase.Free);
        }

        // False - прервали.
        private async UniTask<bool> PlayPhaseAsync(float duration, CancellationToken token)
        {
            while (PhaseTime < duration)
            {
                if (await UniTask.Yield(PlayerLoopTiming.Update, token).SuppressCancellationThrow())
                {
                    return false;
                }

                PhaseTime += Time.deltaTime;
                m_Hold.Tick(Time.deltaTime);
            }

            return true;
        }

        private void SetPhase(WheelchairPhase phase)
        {
            PhaseTime = 0f;
            m_Phase.Value = phase;
        }

        /// <summary>
        /// Бросить кресло сразу, без анимации.
        /// </summary>
        private void Abort()
        {
            if (m_Phase.Value == WheelchairPhase.Free)
            {
                return;
            }

            CancelPhases();

            if (m_Player != null)
            {
                m_PlayerPush.EndPush();
            }

            m_Hold.Drop();
            SetPhase(WheelchairPhase.Free);
            m_IsGrabbed.Value = false;
            m_HasPlayer.Value = false;
        }

        private void CancelPhases()
        {
            m_Cancellation?.Cancel();
            m_Cancellation?.Dispose();
            m_Cancellation = null;
        }

        #endregion

        private void UpdateMood(float deltaTime)
        {
            m_Temper.Tick(Vector3.Distance(m_Player.transform.position, transform.position), deltaTime);
            m_Mood.Value = m_Temper.Mood;
        }

        /// <summary>
        /// Кресло свободно, игрок рядом - сзади или сбоку - и за ручками ему есть где встать.
        /// </summary>
        private bool CanBeGrabbed()
        {
            if (m_Phase.Value != WheelchairPhase.Free || m_PlayerCapture.IsCaptured)
            {
                return false;
            }

            var toPlayer = m_Player.transform.position - transform.position;

            if (toPlayer.sqrMagnitude > m_GrabDistance * m_GrabDistance)
            {
                return false;
            }

            toPlayer.y = 0f;
            return Vector3.Angle(-transform.forward, toPlayer) <= m_GrabAngle && m_Surroundings.IsBodyFree(transform.TransformPoint(StandPoint));
        }

        // Коробки кресла повёрнуты так же, как корень.
        private Bounds GetFootprint()
        {
            var footprint = new Bounds();

            for (int i = 0; i < m_Boxes.Length; i++)
            {
                var box = m_Boxes[i];
                var bounds = new Bounds(transform.InverseTransformPoint(box.transform.TransformPoint(box.center)), box.size);

                if (i == 0)
                {
                    footprint = bounds;
                }
                else
                {
                    footprint.Encapsulate(bounds);
                }
            }

            return footprint;
        }

        private void OnDisable()
        {
            Abort();
            m_CanGrab.Value = false;
        }

        private void OnDestroy()
        {
            m_Surroundings?.Dispose();
            m_Phase.Dispose();
            m_Mood.Dispose();
            m_CanGrab.Dispose();
            m_IsGrabbed.Dispose();
            m_HasPlayer.Dispose();
            m_Bumped.Dispose();
        }
    }
}
