using AZE.AdvancedFirstPerson;
using DG.Tweening;
using Game.Scripts.Contracts;
using Game.Scripts.InteractionObjects.Controllers;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.InteractionObjects.View
{
    /// <summary>
    /// Камера игрока, пока он толкает предмет плечом (удержание E, InteractionHold): голова поворачивается влево и
    /// наклоняется (толкают правым плечом), а по мере того, как предмет кренится, камера подаётся вперёд и чуть вниз -
    /// игрок продолжает давить. Вместе с поворотом голова смещается к правому плечу (m_HeadShift, в осях предмета),
    /// а взгляд, если игрок смотрит в сторону от предмета, приводится в границы (m_LookLeft, m_LookRight, m_LookUp, m_LookDown).
    /// Отпустили E или предмет упал - камера плавно возвращается. Меняет только смещение
    /// поверх обычного взгляда (IPlayerCameraOffset) и только пока держат этот предмет; другая анимация камеры - другой
    /// такой компонент, нет компонента - камера не двигается.
    /// </summary>
    [JDIMonoController]
    [DefaultExecutionOrder(50)]
    public class InteractionHoldShoulderPushCameraView : MonoBehaviour
    {
        [Inject] private IPlayerCameraOffset m_CameraOffset;
        [Inject] private IPlayerMoveController m_PlayerMoveController;

        [SerializeField] private InteractionHold m_Hold;

        [Header("Поворот и сдвиг головы")]
        [Tooltip("На сколько градусов голова поворачивается влево (толкают правым плечом); меньше нуля - вправо.")]
        [SerializeField, Range(-45f, 45f)] private float m_Yaw = 17f;

        [Tooltip("Наклон головы, градусы (больше нуля - к левому плечу).")]
        [SerializeField, Range(-20f, 20f)] private float m_Roll = 7.5f;

        [Tooltip("На сколько метров голова смещается, пока толкают: x - вправо вдоль предмета (к правому плечу), y - вверх, " +
                 "z - вперёд, к предмету. От того, куда игрок смотрит, не зависит.")]
        [SerializeField] private Vector3 m_HeadShift = Vector3.zero;

        [Tooltip("Куда толкают - направление в осях этого объекта (0, 0, 1 - вперёд по его оси Z). От него отсчитываются " +
                 "сдвиг головы и границы взгляда.")]
        [SerializeField] private Vector3 m_Forward = Vector3.forward;

        [Tooltip("За сколько секунд голова поворачивается и смещается, когда начали толкать.")]
        [SerializeField, Min(0f)] private float m_TurnDuration = 0.5f;

        [Tooltip("Как голова поворачивается и смещается (кривая DOTween).")]
        [SerializeField] private Ease m_TurnEase = Ease.InOutSine;

        [Header("Куда можно смотреть, пока толкают")]
        [Tooltip("На сколько градусов влево от направления толкания (m_Forward) игрок может смотреть. Смотрит дальше - взгляд " +
                 "плавно приводится к границе, отпустили - возвращается. Поворот и наклон головы (m_Yaw, m_LeanPitch) " +
                 "добавляются сверху. Влево и вправо по 180 - без ограничения.")]
        [SerializeField, Range(0f, 180f)] private float m_LookLeft = 180f;

        [Tooltip("...и вправо - не дальше стольких градусов.")]
        [SerializeField, Range(0f, 180f)] private float m_LookRight = 180f;

        [Tooltip("На сколько градусов вверх от горизонта игрок может смотреть. 90 - без ограничения.")]
        [SerializeField, Range(0f, 90f)] private float m_LookUp = 90f;

        [Tooltip("...и вниз - не дальше стольких градусов.")]
        [SerializeField, Range(0f, 90f)] private float m_LookDown = 90f;

        [Header("Подача вперёд за предметом")]
        [Tooltip("На сколько метров камера подаётся вперёд, когда предмет вот-вот упадёт.")]
        [SerializeField, Range(0f, 0.5f)] private float m_LeanForward = 0.2f;

        [Tooltip("На сколько градусов взгляд опускается, когда предмет вот-вот упадёт.")]
        [SerializeField, Range(0f, 20f)] private float m_LeanPitch = 5f;

        [Tooltip("Подача от прогресса: по горизонтали прогресс 0..1, по вертикали доля подачи. Как наклон предмета - " +
                 "сначала едва заметна.")]
        [SerializeField] private AnimationCurve m_LeanByProgress = new(new Keyframe(0f, 0f, 0f, 0f), new Keyframe(1f, 1f, 2f, 2f));

        [Tooltip("Плавность подачи: примерно за столько секунд она догоняет прогресс.")]
        [SerializeField, Min(0f)] private float m_LeanFollowTime = 0.3f;

        [Header("Возврат")]
        [Tooltip("За сколько секунд камера возвращается, когда E отпустили (вместе с предметом).")]
        [SerializeField, Min(0f)] private float m_ReleaseDuration = 0.8f;

        [Tooltip("За сколько секунд камера возвращается, когда предмет начал падать.")]
        [SerializeField, Min(0f)] private float m_CompleteDuration = 0.5f;

        [Tooltip("Как камера возвращается (кривая DOTween).")]
        [SerializeField] private Ease m_ReturnEase = Ease.InOutSine;

        private readonly CompositeDisposable m_Disposables = new();
        private float m_Turn;
        private float m_Lean;
        private float m_LeanVelocity;
        private float m_LookYaw;
        private Vector3 m_Rotation;
        private Vector3 m_Position;
        private bool m_IsDriving;
        private Tween m_Tween;

        private void Start()
        {
            if (m_Hold == null)
            {
                Debug.LogWarning($"[{nameof(InteractionHoldShoulderPushCameraView)}] {name}: не назначено действие.", this);
                return;
            }

            m_Hold.IsHolding
                .Skip(1)
                .Subscribe(OnHoldingChanged)
                .AddTo(m_Disposables);

            m_Hold.HoldProgress
                .Skip(1)
                .Subscribe(OnProgressChanged)
                .AddTo(m_Disposables);

            m_Hold.IsCompleted
                .Skip(1)
                .Where(isCompleted => isCompleted)
                .Subscribe(_ => Return(m_CompleteDuration))
                .AddTo(m_Disposables);
        }

        // Взгляд этого кадра PlayerCameraController ставит в LateUpdate (порядок 0), Cinemachine берёт его там же позже
        // (порядок 100): смещение пересчитывается между ними, иначе оно отстаёт на кадр. Его уже поставил кто-то другой
        // (игрока бросили) - не трогаем.
        private void LateUpdate()
        {
            if (m_IsDriving && HasCamera() && m_CameraOffset.RotationOffset == m_Rotation && m_CameraOffset.PositionOffset == m_Position)
            {
                Apply();
            }
        }

        private void OnHoldingChanged(bool isHolding)
        {
            if (!isHolding)
            {
                Return(m_Hold.IsCompleted.CurrentValue ? m_CompleteDuration : m_ReleaseDuration);
                return;
            }

            if (!HasCamera())
            {
                return;
            }

            m_IsDriving = true;
            m_LeanVelocity = 0f;
            m_Tween?.Kill();
            m_Tween = DOTween
                .To(() => m_Turn, turn => { m_Turn = turn; Apply(); }, 1f, m_TurnDuration)
                .SetEase(m_TurnEase);
        }

        // Пока толкают, прогресс меняется каждый кадр - подача плавно его догоняет.
        private void OnProgressChanged(float progress)
        {
            if (!m_IsDriving || !m_Hold.IsHolding.CurrentValue)
            {
                return;
            }

            m_Lean = Mathf.SmoothDamp(m_Lean, m_LeanByProgress.Evaluate(progress), ref m_LeanVelocity, m_LeanFollowTime);
            Apply();
        }

        private void Return(float duration)
        {
            if (!m_IsDriving)
            {
                return;
            }

            m_Tween?.Kill();
            m_LeanVelocity = 0f;
            float turn = m_Turn;
            float lean = m_Lean;
            m_Tween = DOVirtual
                .Float(1f, 0f, duration, share =>
                {
                    m_Turn = turn * share;
                    m_Lean = lean * share;
                    Apply();
                })
                .SetEase(m_ReturnEase)
                .OnComplete(StopDriving);
        }

        private void Apply()
        {
            if (!HasCamera())
            {
                return;
            }

            m_Rotation = new Vector3(m_LeanPitch * m_Lean, -m_Yaw * m_Turn, m_Roll * m_Turn);
            m_Position = new Vector3(0f, 0f, m_LeanForward * m_Lean);

            // Игрока могли уже выгрузить.
            if (m_PlayerMoveController is PlayerMovementStateMachine player && player != null)
            {
                AddLookAndShift(player.CameraTransform.rotation);
            }

            m_CameraOffset.RotationOffset = m_Rotation;
            m_CameraOffset.PositionOffset = m_Position;
        }

        /// <summary>
        /// Взгляд - в границы, голова - к плечу. look - собственный взгляд игрока, без RotationOffset (поворот самой камеры от
        /// первого лица). CinemachineRecomposer поворачивает его вокруг мирового верха (Pan) и вокруг своей оси вправо (Tilt),
        /// поэтому поправки просто складываются с его углами. PositionOffset CinemachineCameraOffset считает в осях look.
        /// </summary>
        private void AddLookAndShift(Quaternion look)
        {
            Vector3 forward = Vector3.ProjectOnPlane(transform.TransformDirection(m_Forward), Vector3.up);
            Quaternion push = Quaternion.LookRotation(forward, Vector3.up);
            Vector3 correction = GetLookCorrection(Quaternion.Inverse(push) * look) * m_Turn;
            m_Rotation += correction;

            // Вперёд камера подаётся по взгляду, который уже приведён в границы.
            Quaternion allowedLook = Quaternion.AngleAxis(correction.y, Vector3.up) * look * Quaternion.AngleAxis(correction.x, Vector3.right);
            m_Position = Quaternion.Inverse(look) * (allowedLook * m_Position + push * m_HeadShift * m_Turn);
        }

        /// <summary>
        /// На сколько повернуть взгляд, чтобы он оказался в границах. look - взгляд относительно направления толкания.
        /// </summary>
        private Vector3 GetLookCorrection(Quaternion look)
        {
            // Крена у взгляда нет: углы - по осям, а не из eulerAngles, у которых при взгляде в пол и в потолок поворот теряется.
            Vector3 right = look * Vector3.right;
            float yaw = Mathf.Atan2(-right.z, right.x) * Mathf.Rad2Deg;
            float pitch = Mathf.Atan2(-(look * Vector3.forward).y, (look * Vector3.up).y) * Mathf.Rad2Deg;

            // Поворот копится: при переходе через 180 взгляд не перескакивает к другой границе.
            m_LookYaw += Mathf.DeltaAngle(m_LookYaw, yaw);

            return new Vector3(
                Mathf.Clamp(pitch, -m_LookUp, m_LookDown) - pitch,
                m_LookLeft + m_LookRight < 360f ? Mathf.Clamp(m_LookYaw, -m_LookLeft, m_LookRight) - m_LookYaw : 0f,
                0f);
        }

        private void StopDriving()
        {
            m_Tween = null;
            m_Turn = 0f;
            m_Lean = 0f;
            m_LookYaw = 0f;

            if (m_IsDriving && HasCamera())
            {
                m_CameraOffset.ResetOffset();
            }

            m_IsDriving = false;
        }

        // Камеры игрока может не быть (сцена без игрока) или её уже выгрузили.
        private bool HasCamera()
        {
            return m_CameraOffset != null && !(m_CameraOffset is Object cameraObject && cameraObject == null);
        }

        private void OnDisable()
        {
            m_Tween?.Kill();
            StopDriving();
        }

        private void OnDestroy()
        {
            m_Tween?.Kill();
            m_Disposables.Dispose();
        }
    }
}
