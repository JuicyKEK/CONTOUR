using Game.Scripts.NPC.Runtime.Core;
using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.Fearful
{
    /// <summary>
    /// Общее для состояний, в которых пугливый монстр бежит или крадётся: двери на пути, прибытие, поворот к игроку.
    /// </summary>
    public static class FearfulMoves
    {
        private const float FaceDegreesPerSecond = 360f;

        /// <summary>
        /// Закрытая дверь впереди (как в NpcMoveToState): незапертую открывает, если тип бота умеет (бегом - с разбега); у
        /// запертой встаёт. true - дальше не пройти.
        /// </summary>
        public static bool HandleDoorAhead(NpcBlackboard blackboard, bool isRunning)
        {
            var door = NpcDoorNavigator.DetectDoorAhead(blackboard);

            if (door == null)
            {
                NpcNavigation.SetStopped(blackboard.Agent, false);
                return false;
            }

            if (!door.IsLocked.CurrentValue && blackboard.Definition.CanOpenDoors)
            {
                if (isRunning)
                {
                    door.TryRushOpen(blackboard.Controller.GetDoorOpener(true), blackboard.Self.position);
                }
                else
                {
                    door.TryOpenBy(blackboard.Controller.GetDoorOpener(false));
                }

                NpcNavigation.SetStopped(blackboard.Agent, false);
                return false;
            }

            NpcNavigation.SetStopped(blackboard.Agent, true);
            return true;
        }

        /// <summary>Дошёл до цели пути.</summary>
        public static bool HasArrived(NpcBlackboard blackboard)
        {
            return NpcNavigation.HasArrived(blackboard.Agent, 0.1f);
        }

        /// <summary>Поворачивается к игроку (по полу). true - уже смотрит на него (или игрока нет).</summary>
        public static bool FacePlayer(NpcBlackboard blackboard, float deltaTime)
        {
            var player = blackboard.PlayerTransform;

            if (player == null)
            {
                return true;
            }

            NpcNavigation.FaceTowards(blackboard.Self, player.position, FaceDegreesPerSecond, deltaTime);
            var direction = player.position - blackboard.Self.position;
            direction.y = 0f;
            return direction.sqrMagnitude < 0.01f || Vector3.Angle(blackboard.Self.forward, direction) < 10f;
        }
    }
}
