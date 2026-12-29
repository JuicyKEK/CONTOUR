using Game.Scripts.NPC.Runtime.Core;
using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.Flesh
{
    /// <summary>
    /// Flesh_3 бродит по морозильнику (подменяет Patrol - его спокойное поведение): места выбирает сам на своём NavMesh
    /// (FleshRoamPicker - где давно не был), идёт шагом (Patrol Speed типа бота), дойдя - стоит Roam Pause секунд и идёт
    /// дальше. Маршрута и точек нет: стены передвинули, NavMesh перепекли - бродит по-новому.
    /// Видит игрока в морозильнике - погоня; слух включён и услышал бег - бежит на звук (FleshSenses).
    /// </summary>
    public class FleshRoamState : NpcState
    {
        // Не нашёл места - пробует снова через столько секунд.
        private const float RetrySeconds = 1f;
        // Застрял: за столько секунд прошёл меньше StuckMinProgress метров - выбирает другое место.
        private const float StuckCheckInterval = 2f;
        private const float StuckMinProgress = 0.3f;
        // Дошёл, если до места осталось меньше Stopping Distance агента и этого запаса (м).
        private const float ArriveExtra = 0.5f;

        private readonly FleshSenses m_Senses;
        private readonly FleshRoamPicker m_Picker;
        private readonly FleshHuntSettingsSO m_Settings;
        private float m_PauseTimer;
        private float m_RetryTimer;
        private float m_StuckTimer;
        private Vector3 m_StuckCheckPosition;

        public FleshRoamState(FleshSenses senses, FleshRoamPicker picker, FleshHuntSettingsSO settings)
        {
            m_Senses = senses;
            m_Picker = picker;
            m_Settings = settings;
        }

        public override NpcStateId Id => NpcStateId.Patrol;

        public override void Enter(NpcBlackboard blackboard)
        {
            blackboard.PatrolResumeNearest = false;
            m_PauseTimer = 0f;
            m_RetryTimer = 0f;
            blackboard.Controller.PlayAnimationSound("Patrol");
            PickNext(blackboard);
        }

        public override NpcStateId? Tick(NpcBlackboard blackboard, float deltaTime)
        {
            m_Senses.BeginLook(blackboard);
            var next = TickLooking(blackboard, deltaTime);
            m_Senses.EndLook(blackboard);
            return next;
        }

        private NpcStateId? TickLooking(NpcBlackboard blackboard, float deltaTime)
        {
            var reaction = m_Senses.React(blackboard);

            if (reaction.HasValue)
            {
                return reaction;
            }

            if (m_PauseTimer > 0f)
            {
                m_PauseTimer -= deltaTime;

                if (m_PauseTimer <= 0f)
                {
                    PickNext(blackboard);
                }

                return null;
            }

            if (m_RetryTimer > 0f)
            {
                m_RetryTimer -= deltaTime;

                if (m_RetryTimer <= 0f)
                {
                    PickNext(blackboard);
                }

                return null;
            }

            if (NpcNavigation.HasArrived(blackboard.Agent, ArriveExtra))
            {
                StartPause(blackboard);
                return null;
            }

            TickStuck(blackboard, deltaTime);
            return null;
        }

        public override void Exit(NpcBlackboard blackboard)
        {
            NpcNavigation.SetStopped(blackboard.Agent, false);
        }

        private void PickNext(NpcBlackboard blackboard)
        {
            var agent = blackboard.Agent;
            m_StuckTimer = 0f;
            m_StuckCheckPosition = blackboard.Self.position;

            if (!NpcNavigation.IsReady(agent) || !m_Picker.TryPick(Time.time, out var place))
            {
                m_RetryTimer = RetrySeconds;
                return;
            }

            NpcNavigation.SetSpeed(agent, blackboard.Definition.PatrolSpeed);
            NpcNavigation.SetStopped(agent, false);
            NpcNavigation.TrySetDestination(agent, place);
            blackboard.Controller.LogDebug($"бродит: идёт к месту в {Vector3.Distance(place, blackboard.Self.position):0} м");
        }

        private void StartPause(NpcBlackboard blackboard)
        {
            float seconds = Random.Range(m_Settings.RoamPauseMin, m_Settings.RoamPauseMax);

            if (seconds <= 0f)
            {
                PickNext(blackboard);
                return;
            }

            m_PauseTimer = seconds;
            NpcNavigation.Halt(blackboard.Agent);

            if (!string.IsNullOrEmpty(m_Settings.RoamPauseKey))
            {
                blackboard.Controller.PlayAnimationSound(m_Settings.RoamPauseKey);
            }
        }

        private void TickStuck(NpcBlackboard blackboard, float deltaTime)
        {
            m_StuckTimer += deltaTime;

            if (m_StuckTimer < StuckCheckInterval)
            {
                return;
            }

            m_StuckTimer = 0f;
            var position = blackboard.Self.position;

            if ((position - m_StuckCheckPosition).sqrMagnitude < StuckMinProgress * StuckMinProgress)
            {
                blackboard.Controller.LogDebug("бродит: застрял - другое место");
                PickNext(blackboard);
                return;
            }

            m_StuckCheckPosition = position;
        }
    }
}
