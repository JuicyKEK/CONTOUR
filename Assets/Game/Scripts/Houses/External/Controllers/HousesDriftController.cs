using Game.Scripts.Contracts;
using Game.Scripts.Houses.Runtime.Core;
using Game.Scripts.Houses.Runtime.Data;
using Game.Scripts.Houses.Runtime.Interfaces;
using JuicyDI;
using JuicyDI.Attributes;
using UnityEngine;

namespace Game.Scripts.Houses.Controllers
{
    /// <summary>
    /// Пол накренился - игрока сносит вниз по наклону, пока он стоит на ногах. На ходу добавка идёт в его собственную скорость,
    /// стоящего двигает тот же CharacterController: столкновения, шаги и покачивание камеры работают как при обычной ходьбе.
    /// С края не сталкивает: кто просто стоит, тот не упадёт.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(146)]
    [DisallowMultipleComponent]
    public class HousesDriftController : MonoBehaviour, ISequence, IUpdateSequence
    {
        // Пол ищется с этой высоты над ногами и на столько же ниже них: порог и ступенька - ещё не край.
        private const float FloorCheckHeight = 0.4f;
        // Меньше этого игрок ввода не видит и стоит (PlayerIdleState).
        private const float MoveInputThreshold = 0.1f;

        [SerializeField] private HouseSwaySettingsSO m_Settings;

        [Inject] private IHousesPlayerPlace m_Place;
        [Inject] private IHouseSway m_Sway;
        [Inject(IsOptional = true)] private IPlayerCapture m_PlayerCapture;

        public void MethodInit()
        {
        }

        public void MethodStart()
        {
        }

        public void CustomUpdate()
        {
            if (!m_Place.IsInArea || !m_Place.Player.IsGrounded || (m_PlayerCapture != null && m_PlayerCapture.IsCaptured))
            {
                return;
            }

            var lean = SwayRotation.ToLean(m_Sway.Upright);
            float over = lean.magnitude - m_Settings.DriftFromDegrees;

            if (over <= 0f || !HasFloor(lean.normalized))
            {
                return;
            }

            var player = m_Place.Player;
            float share = m_Place.IsIndoors ? 1f : m_Settings.OutdoorDriftShare;
            var drift = lean.normalized * (over * m_Settings.DriftSpeedPerDegree * share);

            if (player.InputHandler.MoveInput.magnitude <= MoveInputThreshold)
            {
                // Стоящий игрок обнуляет свою скорость каждый кадр. Вниз - с той же скоростью, что и он сам: иначе после сдвига
                // вбок он считался бы в воздухе.
                player.Controller.Move((drift + Vector3.up * player.VerticalVelocity) * Time.deltaTime);
                return;
            }

            // На ходу он гасит скорость к нужной с силой MovementSmoothing: столько же добавляем - выходит ровно снос.
            player.CurrentMoveVelocity += drift * Mathf.Clamp01(player.MovementSmoothing * Time.deltaTime);
        }

        private bool HasFloor(Vector3 direction)
        {
            var from = m_Place.Feet + direction * m_Settings.DriftEdgeMeters + Vector3.up * FloorCheckHeight;
            return Physics.Raycast(from, Vector3.down, FloorCheckHeight * 2f, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);
        }
    }
}
