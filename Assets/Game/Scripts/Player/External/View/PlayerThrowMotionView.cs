using AZE.AdvancedFirstPerson;
using Game.Scripts.Player.External.Controllers;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.Player.External.View
{
    /// <summary>
    /// Тело брошенного игрока (IPlayerThrow): глаза сразу там, где их отпустил монстр, дальше полёт по дуге с его
    /// скоростью через CharacterController - стены и потолок останавливают, пол - игрок упал (IPlayerThrowLanding).
    /// Пока игрок брошен, обычное движение (PlayerMovementStateMachine) выключено, а тело - в полный рост, даже если
    /// игрок сидел (кассету с пола берут сидя): камера лёжа опускается от роста стоя (PlayerThrowCameraView), сидя она
    /// уходила под пол. Сидел до броска - вместе с управлением снова садится. Вешается на корень игрока (рядом с
    /// CharacterController: столкновения приходят сюда).
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(124)]
    public class PlayerThrowMotionView : MonoBehaviour, ISequence, IUpdateSequence
    {
        [Inject] private IPlayerThrow m_Throw;
        [Inject] private IPlayerThrowLanding m_Landing;

        [SerializeField] private CharacterController m_Controller;
        [SerializeField] private PlayerMovementStateMachine m_Movement;
        [Tooltip("Камера игрока (глаза): по ней тело ставится так, чтобы глаза оказались там, где их отпустили.")]
        [SerializeField] private Transform m_Camera;
        [Tooltip("Ускорение падения, м/с² (с ним посчитана скорость броска).")]
        [SerializeField, Min(0f)] private float m_Gravity = 9.81f;
        [Tooltip("Какая доля скорости вдоль стены остаётся после удара о стену.")]
        [SerializeField, Range(0f, 1f)] private float m_WallFriction = 0.3f;

        private readonly CompositeDisposable m_Disposables = new();
        private Vector3 m_Velocity;
        private bool m_IsFlying;
        private bool m_IsMovementTaken;
        private bool m_WasMovementEnabled;
        private bool m_IsHeightTaken;
        private float m_HeightBeforeThrow;

        public void MethodInit()
        {
            if (m_Controller == null)
            {
                m_Controller = GetComponent<CharacterController>();
            }

            if (m_Movement == null)
            {
                m_Movement = GetComponent<PlayerMovementStateMachine>();
            }

            if (m_Camera == null && m_Movement != null)
            {
                m_Camera = m_Movement.CameraTransform;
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
                    StartFlight();
                    break;
                case PlayerThrowPhase.None:
                    m_IsFlying = false;
                    ReturnMovement();
                    break;
                default:
                    m_IsFlying = false;
                    break;
            }
        }

        private void StartFlight()
        {
            if (m_Controller == null)
            {
                Debug.LogWarning($"[{nameof(PlayerThrowMotionView)}] {name}: нет CharacterController - игрок не полетит.", this);
                m_Landing.Land();
                return;
            }

            if (!m_IsMovementTaken && m_Movement != null)
            {
                m_WasMovementEnabled = m_Movement.enabled;
                m_Movement.enabled = false;
                m_IsMovementTaken = true;
            }

            StandUp();

            var start = m_Throw.ThrowStart;

            // Тело - по горизонтали туда, куда смотрят глаза; глаза (камера) - ровно в точке, где их отпустили.
            var forward = start.EyeRotation * Vector3.forward;
            forward.y = 0f;
            var yaw = forward.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(forward.normalized) : transform.rotation;
            var eyeOffset = m_Camera != null ? transform.InverseTransformPoint(m_Camera.position) : Vector3.up * m_Controller.height;

            m_Controller.enabled = false;
            transform.SetPositionAndRotation(start.EyePosition - yaw * eyeOffset, yaw);
            m_Controller.enabled = true;

            m_Velocity = start.Velocity;
            m_IsFlying = true;
        }

        public void CustomUpdate()
        {
            if (!m_IsFlying)
            {
                return;
            }

            float deltaTime = Time.deltaTime;
            m_Velocity.y -= m_Gravity * deltaTime;
            var flags = m_Controller.Move(m_Velocity * deltaTime);

            if ((flags & CollisionFlags.Above) != 0 && m_Velocity.y > 0f)
            {
                m_Velocity.y = 0f;
            }

            if ((flags & CollisionFlags.Below) != 0 && m_Velocity.y <= 0f)
            {
                m_IsFlying = false;
                m_Landing.Land();
            }
        }

        // Удар о стену: скорость в стену гасится, вдоль стены - остаётся доля m_WallFriction.
        private void OnControllerColliderHit(ControllerColliderHit hit)
        {
            if (!m_IsFlying || Mathf.Abs(hit.normal.y) > 0.5f)
            {
                return;
            }

            var normal = hit.normal;
            normal.y = 0f;
            normal.Normalize();
            var horizontal = new Vector3(m_Velocity.x, 0f, m_Velocity.z);
            float intoWall = Vector3.Dot(horizontal, normal);

            if (intoWall >= 0f)
            {
                return;
            }

            horizontal = (horizontal - normal * intoWall) * m_WallFriction;
            m_Velocity.x = horizontal.x;
            m_Velocity.z = horizontal.z;
        }

        /// <summary>
        /// Рост стоя сразу (без плавного перехода обычного приседания): рост, центр коллайдера и высота камеры - как у
        /// PlayerMovementStateMachine стоя. Рост до броска запоминается.
        /// </summary>
        private void StandUp()
        {
            if (m_Movement == null || m_IsHeightTaken)
            {
                return;
            }

            m_HeightBeforeThrow = m_Movement.TargetHeight;
            m_IsHeightTaken = true;

            float height = m_Movement.GetStandingHeight();
            m_Movement.TargetHeight = height;
            m_Controller.height = height;
            m_Controller.center = Vector3.up * (height * 0.5f);

            var cameraTransform = m_Movement.CameraTransform;

            if (cameraTransform != null)
            {
                var cameraPosition = cameraTransform.localPosition;
                cameraPosition.y = height - m_Movement.CameraOffset;
                cameraTransform.localPosition = cameraPosition;
            }
        }

        private void ReturnMovement()
        {
            if (!m_IsMovementTaken || m_Movement == null)
            {
                return;
            }

            m_IsMovementTaken = false;

            // Сидел до броска (приседание включено кнопкой и не сброшено) - движение плавно посадит его снова.
            if (m_IsHeightTaken)
            {
                m_IsHeightTaken = false;
                m_Movement.TargetHeight = m_HeightBeforeThrow;
            }

            // Обычное движение начинает с места: без скорости разбега и падения, которые были до броска.
            m_Movement.CurrentMoveVelocity = Vector3.zero;
            m_Movement.VerticalVelocity = m_Movement.InitialFallVelocity;
            m_Movement.enabled = m_WasMovementEnabled;
        }

        private void OnDestroy()
        {
            m_Disposables.Dispose();
        }
    }
}
