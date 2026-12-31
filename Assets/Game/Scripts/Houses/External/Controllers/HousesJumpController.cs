using AZE.AdvancedFirstPerson;
using Game.Scripts.Houses.Runtime.Interfaces;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.Houses.Controllers
{
    /// <summary>
    /// Прыжок игрока - только в подвешенных домах: включает готовый прыжок (PlayerMovementStateMachine.useJump), пока игрок
    /// здесь. В воздухе готовый прыжок летит со скоростью шага, с какого разбега ни прыгай, поэтому на время полёта скорость
    /// шага - та, с которой игрок оттолкнулся. Ушёл из локации - всё как было.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(145)]
    [DisallowMultipleComponent]
    public class HousesJumpController : MonoBehaviour, IHousesJump, ISequence, IUpdateSequence
    {
        [Inject] private IHousesPlayerPlace m_Place;

        private readonly Subject<Unit> m_Jumped = new();
        private PlayerMovementStateMachine m_Player;
        private bool m_UsedJump;
        private bool m_WasRising;
        private float m_WalkSpeed;
        private float m_GroundSpeed;

        public Observable<Unit> Jumped => m_Jumped;

        public void MethodInit()
        {
        }

        public void MethodStart()
        {
        }

        public void CustomUpdate()
        {
            if (!m_Place.IsInArea)
            {
                TurnOff();
                return;
            }

            TurnOn();
            bool isRising = m_Player.VerticalVelocity > 0f;

            if (isRising && !m_WasRising)
            {
                m_Jumped.OnNext(Unit.Default);
            }

            m_WasRising = isRising;

            if (isRising || !m_Player.IsGrounded)
            {
                m_Player.WalkSpeed = Mathf.Max(m_WalkSpeed, m_GroundSpeed);
                return;
            }

            m_Player.WalkSpeed = m_WalkSpeed;
            var velocity = m_Player.CurrentMoveVelocity;
            velocity.y = 0f;
            m_GroundSpeed = Mathf.Min(velocity.magnitude, m_Player.RunSpeed);
        }

        private void TurnOn()
        {
            if (m_Player != null)
            {
                return;
            }

            m_Player = m_Place.Player;
            m_UsedJump = m_Player.useJump;
            m_WalkSpeed = m_Player.WalkSpeed;
            m_GroundSpeed = m_WalkSpeed;
            m_Player.useJump = true;
        }

        private void TurnOff()
        {
            if (m_Player == null)
            {
                return;
            }

            m_Player.useJump = m_UsedJump;
            m_Player.WalkSpeed = m_WalkSpeed;
            m_Player = null;
        }

        private void OnDisable()
        {
            TurnOff();
        }

        private void OnDestroy()
        {
            m_Jumped.Dispose();
        }
    }
}
