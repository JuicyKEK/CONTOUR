using DG.Tweening;
using Game.Scripts.Audio.Interfaces;
using Game.Scripts.Player.External.Controllers;
using Game.Scripts.Player.Runtime.Interfaces;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.Player.External.View
{
    /// <summary>
    /// Камера и звук брошенного игрока (IPlayerThrow). В момент броска взгляд продолжается из глаз в анимации монстра
    /// (наклон и крен - смещением поверх обычного взгляда, IPlayerCameraOffset), в полёте запрокидывается, при падении
    /// камера падает к полу (звук падения - SoundPlayer на этом же объекте), пока игрок встаёт - возвращается.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(125)]
    public class PlayerThrowCameraView : MonoBehaviour, ISequence, ISoundPlay
    {
        [Inject] private IPlayerThrow m_Throw;
        [Inject] private IPlayerCameraOffset m_CameraOffset;

        [Tooltip("Камера игрока (глаза), которую поворачивает обычное управление: от её наклона считается наклон в момент броска.")]
        [SerializeField] private Transform m_Camera;

        [Header("Полёт")]
        [Tooltip("Куда поворачивается взгляд в полёте, градусы (больше нуля - вниз; вбок; на левое плечо).")]
        [SerializeField] private Vector3 m_FlightRotation = new(-30f, 0f, 8f);
        [Tooltip("За сколько секунд.")]
        [SerializeField, Min(0.01f)] private float m_FlightTurnDuration = 0.5f;

        [Header("Падение")]
        [Tooltip("Взгляд лёжа, градусы.")]
        [SerializeField] private Vector3 m_LieRotation = new(-55f, 0f, 14f);
        [Tooltip("Сдвиг камеры лёжа, м (в её осях: y - вверх).")]
        [SerializeField] private Vector3 m_LiePosition = new(0f, -1.1f, 0f);
        [Tooltip("За сколько секунд камера падает к полу.")]
        [SerializeField, Min(0.01f)] private float m_FallDuration = 0.18f;

        private readonly CompositeDisposable m_Disposables = new();
        private readonly Subject<Unit> m_IsPlaySound = new();
        private Vector3 m_Rotation;
        private Vector3 m_Position;
        private bool m_IsActive;
        private Tween m_Tween;

        public Subject<Unit> IsPlaySound => m_IsPlaySound;

        public void MethodInit()
        {
        }

        public void MethodStart()
        {
            m_Throw.Phase
                .Subscribe(OnPhaseChanged)
                .AddTo(m_Disposables);
        }

        private void OnPhaseChanged(PlayerThrowPhase phase)
        {
            switch (phase)
            {
                case PlayerThrowPhase.Flying:
                    m_IsActive = true;
                    SetCameraOffset(GetThrowStartRotation(), Vector3.zero);
                    TweenOffset(m_FlightRotation, Vector3.zero, m_FlightTurnDuration, Ease.OutQuad);
                    break;
                case PlayerThrowPhase.Lying:
                    m_IsPlaySound.OnNext(Unit.Default);
                    TweenOffset(m_LieRotation, m_LiePosition, m_FallDuration, Ease.OutBack);
                    break;
                case PlayerThrowPhase.GettingUp:
                    TweenOffset(Vector3.zero, Vector3.zero, m_Throw.GetUpDuration, Ease.InOutSine);
                    break;
                default:
                    if (m_IsActive)
                    {
                        m_IsActive = false;
                        m_Tween?.Kill();
                        SetCameraOffset(Vector3.zero, Vector3.zero);
                    }

                    break;
            }
        }

        /// <summary>
        /// Наклон и крен глаз в анимации монстра в момент броска относительно обычного взгляда игрока: с ними картинка
        /// продолжается без скачка (поворот по горизонтали тело игрока уже взяло).
        /// </summary>
        private Vector3 GetThrowStartRotation()
        {
            var eyeRotation = m_Throw.ThrowStart.EyeRotation;
            var eyeForward = eyeRotation * Vector3.forward;
            float eyePitch = -Mathf.Asin(Mathf.Clamp(eyeForward.y, -1f, 1f)) * Mathf.Rad2Deg;
            float cameraPitch = m_Camera != null ? -Mathf.Asin(Mathf.Clamp(m_Camera.forward.y, -1f, 1f)) * Mathf.Rad2Deg : 0f;
            var levelUp = Vector3.ProjectOnPlane(Vector3.up, eyeForward);
            float roll = levelUp.sqrMagnitude > 0.0001f ? Vector3.SignedAngle(levelUp, eyeRotation * Vector3.up, eyeForward) : 0f;
            return new Vector3(eyePitch - cameraPitch, 0f, roll);
        }

        private void TweenOffset(Vector3 rotation, Vector3 position, float duration, Ease ease)
        {
            m_Tween?.Kill();
            var fromRotation = m_Rotation;
            var fromPosition = m_Position;
            float progress = 0f;
            m_Tween = DOTween.To(() => progress, value =>
                {
                    progress = value;
                    SetCameraOffset(Vector3.LerpUnclamped(fromRotation, rotation, value), Vector3.LerpUnclamped(fromPosition, position, value));
                }, 1f, duration)
                .SetEase(ease);
        }

        private void SetCameraOffset(Vector3 rotation, Vector3 position)
        {
            m_Rotation = rotation;
            m_Position = position;

            // Камеры игрока может не быть (сцена без игрока) или её уже выгрузили.
            if (m_CameraOffset == null || m_CameraOffset is Object cameraObject && cameraObject == null)
            {
                return;
            }

            m_CameraOffset.RotationOffset = rotation;
            m_CameraOffset.PositionOffset = position;
        }

        private void OnDestroy()
        {
            m_Tween?.Kill();
            m_Disposables.Dispose();
            m_IsPlaySound.Dispose();
        }
    }
}
