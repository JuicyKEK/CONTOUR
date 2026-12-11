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
    /// камера падает к полу (звук падения - SoundPlayer на этом же объекте): игрок лежит на спине и смотрит в потолок.
    /// Тот, кто бросил, пробегает над лежащим - камера трясётся. Пока игрок встаёт - возвращается.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(125)]
    public class PlayerThrowCameraView : MonoBehaviour, ISequence, IUpdateSequence, ISoundPlay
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
        [Tooltip("Наклон взгляда лёжа, градусы от горизонта, как бы игрок ни смотрел до броска (больше нуля - вниз; -90 - строго в потолок).")]
        [SerializeField, Range(-90f, 90f)] private float m_LiePitch = -90f;
        [Tooltip("Наклон головы лёжа, градусы (больше нуля - к левому плечу).")]
        [SerializeField] private float m_LieRoll;
        [Tooltip("Высота глаз над полом лёжа, м.")]
        [SerializeField, Min(0.05f)] private float m_LieHeight = 0.25f;
        [Tooltip("Тело игрока: пол лежащего ищется под его ногами. Пусто - CharacterController на этом объекте или выше.")]
        [SerializeField] private CharacterController m_Controller;
        [Tooltip("Слои пола, от которого считается высота глаз лёжа.")]
        [SerializeField] private LayerMask m_FloorLayers = 1;
        [Tooltip("За сколько секунд камера падает к полу.")]
        [SerializeField, Min(0.01f)] private float m_FallDuration = 0.18f;

        [Header("Пробегает над лежащим")]
        [Tooltip("Тот, кто бросил, ближе этого к глазам лежащего (по горизонтали, м) - камера трясётся (один раз за падение).")]
        [SerializeField, Min(0f)] private float m_TrampleDistance = 0.5f;
        [Tooltip("Тряска: сила поворота, градусы (наклон, вбок, крен).")]
        [SerializeField] private Vector3 m_TrampleShakeRotation = new(4f, 4f, 3f);
        [Tooltip("Тряска: сила сдвига, м.")]
        [SerializeField, Min(0f)] private float m_TrampleShakeOffset = 0.04f;
        [Tooltip("Тряска: за сколько секунд затихает.")]
        [SerializeField, Min(0.01f)] private float m_TrampleShakeDuration = 0.4f;
        [Tooltip("Тряска: сколько колебаний.")]
        [SerializeField, Min(1)] private int m_TrampleShakeVibrato = 12;

        // Пол ищется лучом вниз от ног игрока: луч начинается на столько выше ног, м...
        private const float FloorSearchUp = 0.5f;
        // ...и уходит ниже ног не дальше этого, м.
        private const float FloorSearchDown = 1f;

        private readonly CompositeDisposable m_Disposables = new();
        private readonly Subject<Unit> m_IsPlaySound = new();
        private readonly RaycastHit[] m_FloorHits = new RaycastHit[8];
        private Vector3 m_Rotation;
        private Vector3 m_Position;
        private Vector3 m_Shake;
        private Vector3 m_ShakeOffset;
        private bool m_IsActive;
        private bool m_IsTrampled;
        private Tween m_Tween;
        private Tween m_ShakeTween;
        private Tween m_ShakeOffsetTween;

        public Subject<Unit> IsPlaySound => m_IsPlaySound;

        public void MethodInit()
        {
            if (m_Controller == null)
            {
                m_Controller = GetComponentInParent<CharacterController>();
            }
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
                    m_IsTrampled = false;
                    TweenOffset(GetLieRotation(), GetLiePosition(), m_FallDuration, Ease.OutBack);
                    break;
                case PlayerThrowPhase.GettingUp:
                    TweenOffset(Vector3.zero, Vector3.zero, m_Throw.GetUpDuration, Ease.InOutSine);
                    break;
                default:
                    if (m_IsActive)
                    {
                        m_IsActive = false;
                        m_Tween?.Kill();
                        StopShake();
                        SetCameraOffset(Vector3.zero, Vector3.zero);
                    }

                    break;
            }
        }

        public void CustomUpdate()
        {
            if (m_IsTrampled || m_Camera == null || m_Throw.Phase.CurrentValue != PlayerThrowPhase.Lying)
            {
                return;
            }

            var thrower = m_Throw.ThrowStart.Thrower;

            if (thrower == null)
            {
                return;
            }

            var offset = thrower.position - m_Camera.position;
            offset.y = 0f;

            if (offset.sqrMagnitude > m_TrampleDistance * m_TrampleDistance)
            {
                return;
            }

            m_IsTrampled = true;
            Shake();
        }

        /// <summary>
        /// Взгляд лёжа поверх обычного взгляда: наклон - так, чтобы от горизонта вышел m_LiePitch, каким бы ни был обычный
        /// взгляд (с ним игрока схватили - например, смотрел вниз на кассету); крен - m_LieRoll.
        /// </summary>
        private Vector3 GetLieRotation()
        {
            float cameraPitch = m_Camera != null ? -Mathf.Asin(Mathf.Clamp(m_Camera.forward.y, -1f, 1f)) * Mathf.Rad2Deg : 0f;
            return new Vector3(m_LiePitch - cameraPitch, 0f, m_LieRoll);
        }

        /// <summary>
        /// Сдвиг камеры лёжа: строго вниз, до m_LieHeight над полом (GetFloorHeight). Сдвиг задаётся в осях обычного
        /// взгляда, поэтому вертикаль переводится в них.
        /// </summary>
        private Vector3 GetLiePosition()
        {
            // Без камеры или тела игрока пол не найти - камера не опускается.
            if (m_Camera == null || m_Controller == null)
            {
                return Vector3.zero;
            }

            float drop = Mathf.Max(0f, m_Camera.position.y - GetFloorHeight() - m_LieHeight);
            return Quaternion.Inverse(m_Camera.rotation) * (Vector3.down * drop);
        }

        /// <summary>
        /// Высота пола под лежащим игроком: луч вниз от чуть выше ног (низ CharacterController), своё тело не в счёт, из
        /// попаданий - самое высокое. Пола не нашлось (полёт кончился по времени, не на полу) - пол там, где низ тела.
        /// </summary>
        private float GetFloorHeight()
        {
            var feet = m_Controller.transform.TransformPoint(m_Controller.center + Vector3.down * (m_Controller.height * 0.5f));
            float floor = feet.y - m_Controller.skinWidth;
            bool isFound = false;
            int count = Physics.RaycastNonAlloc(feet + Vector3.up * FloorSearchUp, Vector3.down, m_FloorHits,
                FloorSearchUp + FloorSearchDown, m_FloorLayers, QueryTriggerInteraction.Ignore);

            for (int i = 0; i < count; i++)
            {
                var hit = m_FloorHits[i];

                if (hit.collider == m_Controller || isFound && hit.point.y <= floor)
                {
                    continue;
                }

                floor = hit.point.y;
                isFound = true;
            }

            return floor;
        }

        private void Shake()
        {
            StopShake();
            m_ShakeTween = DOTween.Shake(() => m_Shake, value =>
                {
                    m_Shake = value;
                    ApplyCameraOffset();
                }, m_TrampleShakeDuration, m_TrampleShakeRotation, m_TrampleShakeVibrato)
                .OnComplete(() =>
                {
                    m_Shake = Vector3.zero;
                    ApplyCameraOffset();
                });
            m_ShakeOffsetTween = DOTween.Shake(() => m_ShakeOffset, value =>
                {
                    m_ShakeOffset = value;
                    ApplyCameraOffset();
                }, m_TrampleShakeDuration, Vector3.one * m_TrampleShakeOffset, m_TrampleShakeVibrato)
                .OnComplete(() =>
                {
                    m_ShakeOffset = Vector3.zero;
                    ApplyCameraOffset();
                });
        }

        private void StopShake()
        {
            m_ShakeTween?.Kill();
            m_ShakeOffsetTween?.Kill();
            m_Shake = Vector3.zero;
            m_ShakeOffset = Vector3.zero;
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
            ApplyCameraOffset();
        }

        private void ApplyCameraOffset()
        {
            // Камеры игрока может не быть (сцена без игрока) или её уже выгрузили.
            if (m_CameraOffset == null || m_CameraOffset is Object cameraObject && cameraObject == null)
            {
                return;
            }

            m_CameraOffset.RotationOffset = m_Rotation + m_Shake;
            m_CameraOffset.PositionOffset = m_Position + m_ShakeOffset;
        }

        private void OnDestroy()
        {
            m_Tween?.Kill();
            m_ShakeTween?.Kill();
            m_ShakeOffsetTween?.Kill();
            m_Disposables.Dispose();
            m_IsPlaySound.Dispose();
        }
    }
}
