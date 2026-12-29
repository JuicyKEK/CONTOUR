using Game.Scripts.NPC.Runtime.Core;
using UnityEngine;

namespace Game.Scripts.NPC.Runtime.States
{
    /// <summary>
    /// Идёт в точку по команде (NpcController.MoveTo, шаг графа "NPC/Move To Point") спокойно, быстро или бегом
    /// и там останавливается (дальше - Idle), сообщив о прибытии (условие графа "NPC/Arrived").
    /// Точно в точку (галочка в шаге графа): агент идёт до самой точки (Stopping Distance агента на время шага - 0), без
    /// доезда на месте.
    /// Двери на пути: незапертые открывает (если умеет), у запертых стучит и ждёт, пока откроют.
    /// На игрока сам не реагирует - поведением управляет тот, кто дал команду.
    /// </summary>
    public class NpcMoveToState : NpcState
    {
        private const float FaceDegreesPerSecond = 360f;
        // Точно в точку: прибыл, если до точки осталось меньше этого (м).
        private const float ArriveDistance = 0.02f;
        // Точно в точку: агент встал сам, не дойдя до точки (обходит другого бота и т.п.), - прибыл, если ближе прежнего
        // допуска (Stopping Distance агента и 5 см) и стоит (медленнее этого, м/с).
        private const float StoppedSpeed = 0.05f;

        private bool m_HasArrived;
        private bool m_HasDestination;
        private bool m_IsExact;
        private float m_StoppingDistance = -1f;

        public override NpcStateId Id => NpcStateId.MoveTo;

        public override void Enter(NpcBlackboard blackboard)
        {
            m_HasArrived = false;
            m_IsExact = blackboard.IsMoveExact;
            blackboard.DoorKnockTimer = 0f;
            NpcNavigation.SetSpeed(blackboard.Agent, blackboard.GetSpeed(blackboard.MovePace));
            NpcNavigation.SetStopped(blackboard.Agent, false);

            // Точно в точку: агент идёт до самой точки, а не до Stopping Distance от неё.
            if (m_IsExact && blackboard.Agent != null)
            {
                if (m_StoppingDistance < 0f)
                {
                    m_StoppingDistance = blackboard.Agent.stoppingDistance;
                }

                blackboard.Agent.stoppingDistance = 0f;
            }

            m_HasDestination = NpcNavigation.TrySetDestination(blackboard.Agent, blackboard.MoveTarget);
            blackboard.Controller.PlayAnimationSound(GetStartSoundKey(blackboard));
        }

        /// <summary>Ключ анимации и звука начала движения - по темпу. Наследник может заменить его (null - без звука).</summary>
        protected virtual string GetStartSoundKey(NpcBlackboard blackboard)
        {
            switch (blackboard.MovePace)
            {
                case NpcPace.Chase:
                    return "Chase";
                case NpcPace.Search:
                    return "Search";
                default:
                    return "Patrol";
            }
        }

        public override NpcStateId? Tick(NpcBlackboard blackboard, float deltaTime)
        {
            if (m_HasArrived)
            {
                return TickArrived(blackboard, deltaTime);
            }

            // Точно в точку и уже в точке: дверь "впереди" (за точкой - куда он смотрит, пути больше нет) не на его пути, у неё
            // не стучит.
            bool isAtTarget = m_IsExact && m_HasDestination && HasArrived(blackboard.Agent) && IsNearTarget(blackboard);
            var door = isAtTarget ? null : NpcDoorNavigator.DetectDoorAhead(blackboard);

            if (door != null)
            {
                if (!door.IsLocked.CurrentValue && blackboard.Definition.CanOpenDoors)
                {
                    if (blackboard.MovePace == NpcPace.Chase)
                    {
                        // Бегом - дверь распахивается с разбега, створкой от бота.
                        door.TryRushOpen(blackboard.Controller.GetDoorOpener(true), blackboard.Self.position);
                    }
                    else
                    {
                        door.TryOpenBy(blackboard.Controller.GetDoorOpener(false));
                    }

                    NpcNavigation.SetStopped(blackboard.Agent, false);
                }
                else
                {
                    NpcNavigation.SetStopped(blackboard.Agent, true);
                    blackboard.DoorKnockTimer -= deltaTime;

                    if (blackboard.DoorKnockTimer <= 0f)
                    {
                        blackboard.DoorKnockTimer = blackboard.Definition.KnockInterval;
                        blackboard.Controller.PlayAnimationSound("Knock");
                    }

                    return null;
                }
            }
            else
            {
                NpcNavigation.SetStopped(blackboard.Agent, false);
            }

            // Команда пришла, когда агент ещё не стоял на NavMesh (бот только что включился), - повторяем.
            if (!m_HasDestination)
            {
                m_HasDestination = NpcNavigation.TrySetDestination(blackboard.Agent, blackboard.MoveTarget);
                return null;
            }

            // Встаём точно в точку (у окна, у ворот): допуск - только stoppingDistance агента и 5 см; с галочкой "точно в точку"
            // (перед ударом в дверь) - до самой точки.
            if (!HasArrived(blackboard.Agent) || !IsNearTarget(blackboard))
            {
                return null;
            }

            m_HasArrived = true;

            if (blackboard.Agent != null && blackboard.Agent.pathStatus != UnityEngine.AI.NavMeshPathStatus.PathComplete)
            {
                Debug.LogWarning($"[NPC] {blackboard.Self.name}: точка '{blackboard.MoveTargetKey}' недостижима по NavMesh - бот дошёл " +
                                 "до ближайшего места. Проверьте NavMesh: проёмы дверей, высоту над проходом.", blackboard.Self);
            }

            NpcNavigation.Halt(blackboard.Agent);
            blackboard.Controller.NotifyArrived(blackboard.MoveTargetKey);

            if (!blackboard.MoveTargetRotation.HasValue)
            {
                return NpcStateId.Idle;
            }

            return null;
        }

        private static NpcStateId? TickArrived(NpcBlackboard blackboard, float deltaTime)
        {
            // Доворачиваемся, как повёрнута точка (лицом к окну, к игроку у ворот), и встаём.
            var rotation = blackboard.MoveTargetRotation.GetValueOrDefault(blackboard.Self.rotation);
            blackboard.Self.rotation = Quaternion.RotateTowards(blackboard.Self.rotation, rotation, FaceDegreesPerSecond * deltaTime);

            if (Quaternion.Angle(blackboard.Self.rotation, rotation) < 1f)
            {
                return NpcStateId.Idle;
            }

            return null;
        }

        private bool HasArrived(UnityEngine.AI.NavMeshAgent agent)
        {
            if (!m_IsExact)
            {
                return NpcNavigation.HasArrived(agent, 0.05f);
            }

            if (NpcNavigation.HasArrived(agent, ArriveDistance))
            {
                return true;
            }

            float tolerance = Mathf.Max(0f, m_StoppingDistance) + 0.05f;
            return NpcNavigation.HasArrived(agent, tolerance) && agent.velocity.sqrMagnitude < StoppedSpeed * StoppedSpeed;
        }

        private static bool IsNearTarget(NpcBlackboard blackboard)
        {
            var offset = blackboard.MoveTarget - blackboard.Self.position;
            offset.y = 0f;

            // Цель вне NavMesh или за непроходимым местом: агент дошёл до ближайшей возможной точки - тоже прибытие.
            return offset.magnitude <= 1f
                   || (blackboard.Agent != null && blackboard.Agent.pathStatus != UnityEngine.AI.NavMeshPathStatus.PathComplete);
        }

        public override void Exit(NpcBlackboard blackboard)
        {
            NpcNavigation.SetStopped(blackboard.Agent, false);

            if (blackboard.Agent != null && m_StoppingDistance >= 0f)
            {
                blackboard.Agent.stoppingDistance = m_StoppingDistance;
                m_StoppingDistance = -1f;
            }
        }
    }
}
