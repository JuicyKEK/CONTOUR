using System;
using AZE.AdvancedFirstPerson;
using Cysharp.Threading.Tasks;
using Game.Scripts.InputController;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.Player.External.Controllers
{
    /// <summary>
    /// Бросок игрока (монстр схватил и бросил): пока игрок летит, лежит и встаёт, у него нет управления (движение, обзор,
    /// взаимодействие). Полёт ведёт PlayerThrowMotionView (он и сообщает, что игрок упал), камеру и звук падения -
    /// PlayerThrowCameraView. Вешается на корень игрока.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(123)]
    public class PlayerThrowController : MonoBehaviour, IPlayerThrow, IPlayerThrowLanding, ISequence
    {
        [Inject] private IPlayerCapture m_PlayerCapture;

        [SerializeField] private PlayerMovementStateMachine m_Movement;
        [Tooltip("Сколько секунд игрок лежит после падения.")]
        [SerializeField, Min(0f)] private float m_LieDuration = 0.8f;
        [Tooltip("За сколько секунд встаёт.")]
        [SerializeField, Min(0.05f)] private float m_GetUpDuration = 1.4f;
        [Tooltip("Дольше этого полёт не длится: пол не встретился - считается, что игрок упал.")]
        [SerializeField, Min(0.5f)] private float m_MaxFlightDuration = 3f;

        private readonly ReactiveProperty<PlayerThrowPhase> m_Phase = new(PlayerThrowPhase.None);
        private int m_ThrowNumber;

        public ReadOnlyReactiveProperty<PlayerThrowPhase> Phase => m_Phase;
        public PlayerThrowStart ThrowStart { get; private set; }
        public float LieDuration => m_LieDuration;
        public float GetUpDuration => m_GetUpDuration;

        public void MethodInit()
        {
            if (m_Movement == null)
            {
                m_Movement = GetComponent<PlayerMovementStateMachine>();
            }
        }

        public void MethodStart()
        {
        }

        public void Throw(Vector3 eyePosition, Quaternion eyeRotation, Vector3 velocity, Transform thrower)
        {
            m_ThrowNumber++;
            ThrowStart = new PlayerThrowStart(eyePosition, eyeRotation, velocity, thrower);
            SetControlEnabled(false);

            // Новый бросок, пока не кончился прежний, - виды должны начать заново.
            if (m_Phase.Value != PlayerThrowPhase.None)
            {
                m_Phase.Value = PlayerThrowPhase.None;
            }

            m_Phase.Value = PlayerThrowPhase.Flying;
            FlightTimeoutAsync(m_ThrowNumber).Forget();
        }

        public void Land()
        {
            if (m_Phase.Value != PlayerThrowPhase.Flying)
            {
                return;
            }

            m_Phase.Value = PlayerThrowPhase.Lying;
            GetUpAsync(m_ThrowNumber).Forget();
        }

        private async UniTaskVoid FlightTimeoutAsync(int throwNumber)
        {
            await UniTask.Delay(TimeSpan.FromSeconds(m_MaxFlightDuration), cancellationToken: destroyCancellationToken);

            if (throwNumber == m_ThrowNumber)
            {
                Land();
            }
        }

        private async UniTaskVoid GetUpAsync(int throwNumber)
        {
            var token = destroyCancellationToken;
            await UniTask.Delay(TimeSpan.FromSeconds(m_LieDuration), cancellationToken: token);

            if (throwNumber != m_ThrowNumber)
            {
                return;
            }

            m_Phase.Value = PlayerThrowPhase.GettingUp;
            await UniTask.Delay(TimeSpan.FromSeconds(m_GetUpDuration), cancellationToken: token);

            if (throwNumber != m_ThrowNumber)
            {
                return;
            }

            m_Phase.Value = PlayerThrowPhase.None;

            // Пока лежал, его схватили (другой монстр) - управление не возвращаем.
            if (m_PlayerCapture == null || !m_PlayerCapture.IsCaptured)
            {
                SetControlEnabled(true);
            }
        }

        private void SetControlEnabled(bool isEnabled)
        {
            if (m_Movement != null)
            {
                m_Movement.SetCanMovement(isEnabled);
            }

            var handles = BinController.GetContext()?.GetBeans<IPlayerControlHandle>();

            if (handles == null)
            {
                return;
            }

            foreach (var handle in handles)
            {
                handle?.SetControlEnabled(isEnabled);
            }
        }

        private void OnDestroy()
        {
            m_Phase.Dispose();
        }
    }
}
