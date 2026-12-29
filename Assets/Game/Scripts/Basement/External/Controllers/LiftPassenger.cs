using AZE.AdvancedFirstPerson;
using UnityEngine;

namespace Game.Scripts.Basement.Controllers
{
    /// <summary>
    /// Переносит игрока из одной кабины лифта в такую же другую: то же место и поворот относительно кабины, скорость
    /// повёрнута вместе с ним. Наклон взгляда и присед - состояние самого игрока, они не меняются.
    /// </summary>
    public static class LiftPassenger
    {
        // Лёгкое движение вниз сразу после переноса: контроллер встаёт на пол, и игрок не считается упавшим.
        private const float GroundingMove = 0.05f;

        public static void Move(Transform player, Transform from, Transform to)
        {
            var turn = to.rotation * Quaternion.Inverse(from.rotation);
            var position = to.TransformPoint(from.InverseTransformPoint(player.position));
            var rotation = turn * player.rotation;

            if (!player.TryGetComponent(out CharacterController controller) || !controller.enabled)
            {
                player.SetPositionAndRotation(position, rotation);
                return;
            }

            // Включённый CharacterController вернул бы игрока на прежнее место.
            controller.enabled = false;
            player.SetPositionAndRotation(position, rotation);
            controller.enabled = true;
            controller.Move(Vector3.down * GroundingMove);

            if (player.TryGetComponent(out PlayerMovementStateMachine movement))
            {
                movement.CurrentMoveVelocity = turn * movement.CurrentMoveVelocity;
            }
        }
    }
}
