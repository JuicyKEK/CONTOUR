using DG.Tweening;
using Game.Scripts.InteractionObjects.Controllers;
using Game.Scripts.Player.Runtime.Interfaces;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.InteractionObjects.View
{
    /// <summary>
    /// Камера игрока, пока он толкает предмет плечом (удержание E, InteractionHold): голова поворачивается влево и
    /// наклоняется (толкают правым плечом), а по мере того, как предмет кренится, камера подаётся вперёд и чуть вниз -
    /// игрок продолжает давить. Отпустили E или предмет упал - камера плавно возвращается. Меняет только смещение
    /// поверх обычного взгляда (IPlayerCameraOffset) и только пока держат этот предмет; другая анимация камеры - другой
    /// такой компонент, нет компонента - камера не двигается.
    /// </summary>
    [JDIMonoController]
    public class InteractionHoldShoulderPushCameraView : MonoBehaviour
    {
        [Inject] private IPlayerCameraOffset m_CameraOffset;

        [SerializeField] private InteractionHold m_Hold;

        [Header("Поворот головы")]
        [Tooltip("На сколько градусов голова поворачивается влево (толкают правым плечом); меньше нуля - вправо.")]
        [SerializeField, Range(-45f, 45f)] private float m_Yaw = 17f;

        [Tooltip("Наклон головы, градусы (больше нуля - к левому плечу).")]
        [SerializeField, Range(-20f, 20f)] private float m_Roll = 7.5f;

        [Tooltip("За сколько секунд голова поворачивается, когда начали толкать.")]
        [SerializeField, Min(0f)] private float m_TurnDuration = 0.5f;

        [Tooltip("Как голова поворачивается (кривая DOTween).")]
        [SerializeField] private Ease m_TurnEase = Ease.InOutSine;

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

            m_CameraOffset.RotationOffset = new Vector3(m_LeanPitch * m_Lean, -m_Yaw * m_Turn, m_Roll * m_Turn);
            m_CameraOffset.PositionOffset = new Vector3(0f, 0f, m_LeanForward * m_Lean);
        }

        private void StopDriving()
        {
            m_Tween = null;
            m_Turn = 0f;
            m_Lean = 0f;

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
