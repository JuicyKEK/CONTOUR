using DG.Tweening;
using Game.Scripts.InteractionObjects.Controllers;
using Game.Scripts.Player.Runtime.Interfaces;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.InteractionObjects.View
{
    /// <summary>
    /// Камера игрока, пока идёт действие с предметом (InteractionUse): через Delay секунд голова плавно поворачивается -
    /// к цели Look Target, если она задана (полить цветок - взгляд на горшок), и ещё на Rotation Offset (выпить - голова
    /// запрокидывается), держится так и к концу действия плавно возвращается. Меняет только смещение поверх обычного
    /// взгляда (IPlayerCameraOffset) и только пока идёт это действие; обзор мышью на это время выключен (InteractionUse).
    /// </summary>
    [JDIMonoController]
    public class InteractionUseCameraView : MonoBehaviour, ISequence
    {
        [Inject] private IPlayerCameraOffset m_CameraOffset;

        [Tooltip("Действие с предметом. Пусто - на этом же объекте.")]
        [SerializeField] private InteractionUse m_Use;

        [Tooltip("Куда повернуть взгляд (например горшок цветка). Пусто - взгляд не поворачивается, только Rotation Offset.")]
        [SerializeField] private Transform m_LookTarget;

        [Tooltip("Добавочный поворот головы, градусы: x - наклон взгляда (меньше нуля - запрокинуть голову, больше - вниз), " +
                 "y - влево/вправо (больше нуля - вправо), z - наклон головы к плечу.")]
        [SerializeField] private Vector3 m_RotationOffset = new(-12f, 0f, 0f);

        [Tooltip("Через сколько секунд от начала действия голова начинает поворачиваться.")]
        [SerializeField, Min(0f)] private float m_Delay = 0.5f;

        [Tooltip("За сколько секунд голова поворачивается.")]
        [SerializeField, Min(0.01f)] private float m_TurnDuration = 0.5f;

        [Tooltip("За сколько секунд до конца действия голова начинает возвращаться (и за столько же возвращается).")]
        [SerializeField, Min(0.01f)] private float m_ReturnDuration = 0.5f;

        [Tooltip("Как голова поворачивается и возвращается (кривая DOTween).")]
        [SerializeField] private Ease m_Ease = Ease.InOutSine;

        private readonly CompositeDisposable m_Disposables = new();
        private Sequence m_Sequence;
        private Vector3 m_TargetOffset;
        private bool m_IsDriving;

        public void MethodInit()
        {
        }

        public void MethodStart()
        {
            if (m_Use == null)
            {
                TryGetComponent(out m_Use);
            }

            if (m_Use == null)
            {
                Debug.LogWarning($"[{nameof(InteractionUseCameraView)}] {name}: не назначено действие (InteractionUse).", this);
                return;
            }

            m_Use.IsUsing
                .Skip(1)
                .Where(isUsing => isUsing)
                .Subscribe(_ => Play())
                .AddTo(m_Disposables);
        }

        private void Play()
        {
            if (!HasCamera())
            {
                return;
            }

            m_TargetOffset = m_RotationOffset + GetLookOffset();
            m_IsDriving = true;

            float hold = Mathf.Max(0f, m_Use.Duration - m_Delay - m_TurnDuration - m_ReturnDuration);

            m_Sequence?.Kill();
            m_Sequence = DOTween.Sequence()
                .AppendInterval(m_Delay)
                .Append(DOVirtual.Float(0f, 1f, m_TurnDuration, Apply).SetEase(m_Ease))
                .AppendInterval(hold)
                .Append(DOVirtual.Float(1f, 0f, m_ReturnDuration, Apply).SetEase(m_Ease))
                .OnComplete(StopDriving);
        }

        /// <summary>
        /// На сколько повернуть голову, чтобы смотреть на цель: обзор на время действия выключен, поэтому считается от
        /// того, куда игрок смотрел в начале.
        /// </summary>
        private Vector3 GetLookOffset()
        {
            Camera playerCamera = Camera.main;

            if (m_LookTarget == null || playerCamera == null)
            {
                return Vector3.zero;
            }

            Vector3 toTarget = m_LookTarget.position - playerCamera.transform.position;

            if (toTarget.sqrMagnitude < 1e-6f)
            {
                return Vector3.zero;
            }

            Vector3 angles = playerCamera.transform.rotation.eulerAngles;
            Vector3 targetAngles = Quaternion.LookRotation(toTarget).eulerAngles;

            return new Vector3(Mathf.DeltaAngle(angles.x, targetAngles.x), Mathf.DeltaAngle(angles.y, targetAngles.y), 0f);
        }

        private void Apply(float share)
        {
            if (!HasCamera())
            {
                return;
            }

            m_CameraOffset.RotationOffset = m_TargetOffset * share;
        }

        private void StopDriving()
        {
            m_Sequence = null;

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
            m_Sequence?.Kill();
            StopDriving();
        }

        private void OnDestroy()
        {
            m_Sequence?.Kill();
            m_Disposables.Dispose();
        }
    }
}
