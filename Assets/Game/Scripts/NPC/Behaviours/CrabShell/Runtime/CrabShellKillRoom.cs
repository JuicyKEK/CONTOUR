using Game.Scripts.NPC.Runtime.Core;
using UnityEngine;
using UnityEngine.AI;

namespace Game.Scripts.NPC.Behaviours.CrabShell
{
    /// <summary>
    /// Место под убийство: в клипе Kill_CrabShell он хватает игрока за ноги и заползает на него на 2,5 м вперёд. Перед тем как
    /// схватить, проверяется полоса пола от места бота вперёд (Kill Free Length): стена или ящик на ней - бот переходит вокруг
    /// игрока на ближайший поворот, где полоса свободна (шаг Kill Turn Step, не дальше Kill Turn Max). Игрок остаётся на месте;
    /// убийство ставит бота перед ним по направлению от бота к игроку (NpcPlayerHold.SnapToPlayer).
    /// Тесно в любую сторону (игрок вплотную к стене или стойке) - пара сдвигается вдоль линии убийства от помехи: сначала
    /// наименьший сдвиг игрока (шаг Kill Shift Step, не дальше Kill Shift Max), при нём - наименьший поворот. Не вышло и так -
    /// хватает как стоит.
    /// </summary>
    public sealed class CrabShellKillRoom
    {
        // Высоты проверки над полом, м (с толщиной проверки 0,3 низ - на 0,2: рельсы и мелочь на полу не мешают).
        private static readonly float[] s_Heights = { 0.5f, 1.0f };
        private static readonly RaycastHit[] s_Hits = new RaycastHit[16];
        private static readonly Collider[] s_Overlaps = new Collider[16];
        // Новое место бота (и сдвинутого игрока) должно быть на NavMesh бота не дальше этого, м.
        private const float NavMeshSample = 0.4f;
        // Пол под сдвинутым игроком выше или ниже нынешнего не больше чем на это, м; проверка пути игрока - выше этого над полом.
        private const float ShiftFloorStep = 0.3f;

        private readonly CrabShellSettingsSO m_Settings;
        private readonly Transform m_Self;

        public CrabShellKillRoom(CrabShellSettingsSO settings, Transform self)
        {
            m_Settings = settings;
            m_Self = self;
        }

        /// <param name="distance">На каком расстоянии от игрока бот хватает (Distance анимации убийства).</param>
        public void TurnToFreeSpace(NpcBlackboard blackboard, float distance)
        {
            var player = blackboard.PlayerTransform;

            if (player == null || m_Settings.KillFreeLength <= 0f)
            {
                return;
            }

            var ahead = player.position - m_Self.position;
            ahead.y = 0f;
            ahead = ahead.sqrMagnitude > 0.0001f ? ahead.normalized : m_Self.forward;
            // Физика сцены бота: в игре - общая, в сцене предпросмотра - её собственная.
            var physics = m_Self.gameObject.scene.GetPhysicsScene();

            if (TryTurn(blackboard, physics, ahead, distance, 0f))
            {
                return;
            }

            float shiftStep = m_Settings.KillShiftStep;

            for (float shift = shiftStep; shift <= m_Settings.KillShiftMax + 0.001f; shift += shiftStep)
            {
                if (TryTurn(blackboard, physics, ahead, distance, shift))
                {
                    return;
                }
            }

            blackboard.Controller.LogDebug("убийство: свободного пола нет ни в одну сторону - хватает как стоит");
        }

        /// <summary>Перебор поворотов вокруг игрока при сдвиге игрока на shift метров вдоль линии убийства (0 - на месте).</summary>
        private bool TryTurn(NpcBlackboard blackboard, PhysicsScene physics, Vector3 ahead, float distance, float shift)
        {
            var player = blackboard.PlayerTransform;
            var playerPosition = player.position;
            float step = m_Settings.KillTurnStep;
            int turns = Mathf.FloorToInt(m_Settings.KillTurnMax / step);

            for (int i = 0; i <= turns; i++)
            {
                for (int side = 1; side >= -1; side -= 2)
                {
                    if (i == 0 && side < 0)
                    {
                        continue;
                    }

                    var direction = Quaternion.Euler(0f, step * i * side, 0f) * ahead;

                    // Сначала игрок назад, к боту (помеха впереди), потом вперёд (помеха за спиной бота).
                    for (int sign = -1; sign <= 1; sign += 2)
                    {
                        if (shift <= 0f && sign > 0)
                        {
                            continue;
                        }

                        var offset = direction * (shift * sign);
                        var start = playerPosition + offset - direction * distance;

                        if (!IsFree(physics, start, playerPosition + offset, distance, player, blackboard.Agent, out var onNavMesh, out var killDirection))
                        {
                            continue;
                        }

                        if (shift > 0f && !CanShiftPlayer(physics, player, offset, blackboard.Agent))
                        {
                            continue;
                        }

                        if (i > 0 || shift > 0f)
                        {
                            Move(blackboard.Agent, onNavMesh, killDirection);
                        }

                        if (shift > 0f)
                        {
                            ShiftPlayer(player, offset);
                            blackboard.Controller.LogDebug($"убийство: тесно в любую сторону - игрок сдвинут на {shift * sign:0.00} м, " +
                                                           $"поворот {step * i * side:0} градусов");
                        }
                        else if (i > 0)
                        {
                            blackboard.Controller.LogDebug($"убийство: впереди тесно - перешёл вокруг игрока на {step * i * side:0} градусов");
                        }

                        return true;
                    }
                }
            }

            return false;
        }

        private void Move(NavMeshAgent agent, Vector3 position, Vector3 direction)
        {
            if (agent != null && agent.isOnNavMesh)
            {
                agent.Warp(position);
            }
            else
            {
                m_Self.position = position;
            }

            m_Self.rotation = Quaternion.LookRotation(direction, Vector3.up);
        }

        /// <summary>
        /// Место бота start - на его NavMesh, и от него полоса вперёд свободна. NavMesh мог сдвинуть место (до 0,4 м): убийство
        /// поставит бота на distance от игрока по линии от этого места к игроку (SnapToPlayer) - проверяются именно они.
        /// </summary>
        private bool IsFree(PhysicsScene physics, Vector3 start, Vector3 playerAt, float distance, Transform player, NavMeshAgent agent,
            out Vector3 onNavMesh, out Vector3 direction)
        {
            onNavMesh = start;
            direction = Vector3.zero;

            if (!NavMesh.SamplePosition(start, out var hit, NavMeshSample, Filter(agent)))
            {
                return false;
            }

            onNavMesh = hit.position;
            direction = playerAt - onNavMesh;
            direction.y = 0f;

            if (direction.sqrMagnitude < 0.0001f)
            {
                return false;
            }

            direction.Normalize();
            var from = playerAt - direction * distance;
            from.y = onNavMesh.y;
            float radius = m_Settings.KillProbeRadius;

            foreach (float height in s_Heights)
            {
                var origin = from + Vector3.up * height;
                int overlaps = physics.OverlapSphere(origin, radius, s_Overlaps, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

                for (int i = 0; i < overlaps; i++)
                {
                    if (!IsOwn(s_Overlaps[i].transform, player))
                    {
                        return false;
                    }
                }

                int count = physics.SphereCast(origin, radius, direction, s_Hits, m_Settings.KillFreeLength, Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore);

                for (int i = 0; i < count; i++)
                {
                    if (!IsOwn(s_Hits[i].collider.transform, player))
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        /// <summary>Игрок пройдёт на offset (капсулой своего CharacterController, без пола и ступенек) и встанет на пол.</summary>
        private bool CanShiftPlayer(PhysicsScene physics, Transform player, Vector3 offset, NavMeshAgent agent)
        {
            var target = player.position + offset;

            if (!NavMesh.SamplePosition(target, out var floor, NavMeshSample, Filter(agent)) || Mathf.Abs(floor.position.y - target.y) > ShiftFloorStep)
            {
                return false;
            }

            var controller = player.GetComponent<CharacterController>();
            float radius = controller != null ? controller.radius : 0.3f;
            float height = controller != null ? controller.height : 1.8f;
            var feet = controller != null ? player.TransformPoint(controller.center) - Vector3.up * (height * 0.5f) : player.position;
            var bottom = feet + Vector3.up * (ShiftFloorStep + radius);
            var top = feet + Vector3.up * Mathf.Max(ShiftFloorStep + radius, height - radius);
            int count = physics.CapsuleCast(bottom, top, radius, offset.normalized, s_Hits, offset.magnitude, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);

            for (int i = 0; i < count; i++)
            {
                if (!IsOwn(s_Hits[i].collider.transform, player))
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>Сразу переставить игрока (CharacterController на время выключен - как при броске игрока).</summary>
        private static void ShiftPlayer(Transform player, Vector3 offset)
        {
            var controller = player.GetComponent<CharacterController>();
            bool wasEnabled = controller != null && controller.enabled;

            if (wasEnabled)
            {
                controller.enabled = false;
            }

            player.position += new Vector3(offset.x, 0f, offset.z);

            if (wasEnabled)
            {
                controller.enabled = true;
            }
        }

        private static NavMeshQueryFilter Filter(NavMeshAgent agent)
        {
            return new NavMeshQueryFilter
            {
                agentTypeID = agent != null ? agent.agentTypeID : 0,
                areaMask = agent != null ? agent.areaMask : NavMesh.AllAreas
            };
        }

        private bool IsOwn(Transform hit, Transform player)
        {
            return hit.IsChildOf(m_Self) || hit.IsChildOf(player) || player.IsChildOf(hit);
        }
    }
}
