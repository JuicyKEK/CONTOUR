using Game.Scripts.NPC.Runtime.Core;
using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.Shadow
{
    /// <summary>
    /// Спокойное поведение ElevatorShadow (Patrol): бродит по лабиринту сам, без точек. Пока не накопил отлучку - к местам не
    /// дальше Near Distance от игрока по полу, накопил - дальше (ShadowNearRoam). Пришёл - пауза. Увидел - погоня, услышал -
    /// идёт на звук. Место перестало годиться (игрок ушёл, отлучка кончилась) или застрял - выбирает другое. Первые Start Away
    /// Seconds после загрузки - отлучка; заметил игрока - она кончается. В отлучку после загрузки дорога (и место паузы) раз в
    /// Check Interval проверяется заново (не ближе Away Min Distance к игроку по пути, Start Away Clearance по прямой и не на
    /// виду); перестала годиться (игрок подошёл) - уходит дальше, нет такого места - стоит и через секунду ищет снова.
    /// </summary>
    public class ShadowRoamState : NpcState
    {
        private const float RetrySeconds = 1f;
        private const float StuckCheckInterval = 2f;
        private const float StuckMinProgress = 0.3f;
        private const float ArriveExtra = 0.5f;

        private readonly ShadowSenses m_Senses;
        private readonly ShadowNearRoam m_Roam;
        private readonly ShadowSettingsSO m_Settings;
        private Vector3 m_Place;
        private bool m_IsAway;
        private bool m_HasPlace;
        private bool m_IsHolding;
        private float m_PauseTimer;
        private float m_RetryTimer;
        private float m_CheckTimer;
        private float m_StuckTimer;
        private Vector3 m_StuckCheckPosition;

        public ShadowRoamState(ShadowSenses senses, ShadowNearRoam roam, ShadowSettingsSO settings)
        {
            m_Senses = senses;
            m_Roam = roam;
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
            m_Senses.Begin(blackboard);
            var next = TickSensing(blackboard, deltaTime);
            m_Senses.End(blackboard);
            return next;
        }

        public override void Exit(NpcBlackboard blackboard)
        {
            NpcNavigation.SetStopped(blackboard.Agent, false);
        }

        private NpcStateId? TickSensing(NpcBlackboard blackboard, float deltaTime)
        {
            var reaction = m_Senses.React(blackboard);

            if (reaction.HasValue)
            {
                if (m_Roam.IsStartAway)
                {
                    m_Roam.EndStartAway();
                    blackboard.Controller.LogDebug("бродит: заметил игрока - отлучка после загрузки кончилась");
                }

                return reaction;
            }

            if (m_PauseTimer > 0f)
            {
                m_PauseTimer -= deltaTime;

                if (m_PauseTimer <= 0f)
                {
                    PickNext(blackboard);
                }
                else if (IsStartSpotLost(blackboard, deltaTime))
                {
                    blackboard.Controller.LogDebug("бродит: отлучка после загрузки - игрок подошёл к месту паузы - уходит дальше");
                    m_PauseTimer = 0f;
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

            // Закрытая дверь по пути: открывает; запертая - стоит, пока проверка застревания не выберет другое место.
            ShadowDoors.HandleAhead(blackboard);

            if (NpcNavigation.HasArrived(blackboard.Agent, ArriveExtra))
            {
                StartPause(blackboard);
                return null;
            }

            m_CheckTimer -= deltaTime;

            if (m_CheckTimer <= 0f)
            {
                m_CheckTimer = m_Settings.CheckInterval;

                if (m_HasPlace && !m_Roam.IsStillGood(blackboard.Agent, m_Place, blackboard.PlayerTransform, m_IsAway))
                {
                    blackboard.Controller.LogDebug("бродит: место уже не годится - другое");
                    PickNext(blackboard);
                    return null;
                }

                if (m_HasPlace && m_IsAway && m_Roam.IsStartAway && !m_Roam.IsStartRouteStillHidden(blackboard, m_Place))
                {
                    blackboard.Controller.LogDebug("бродит: отлучка после загрузки - дорога к месту подходит к игроку или на виду - другое");
                    PickNext(blackboard);
                    return null;
                }
            }

            TickStuck(blackboard, deltaTime);
            return null;
        }

        private void PickNext(NpcBlackboard blackboard)
        {
            var agent = blackboard.Agent;
            m_StuckTimer = 0f;
            m_CheckTimer = m_Settings.CheckInterval;
            m_StuckCheckPosition = blackboard.Self.position;
            m_HasPlace = m_Roam.TryPick(blackboard, out m_Place, out m_IsAway);

            if (!m_HasPlace)
            {
                m_RetryTimer = RetrySeconds;

                // В отлучку после загрузки к игроку не идёт: места с дорогой не на виду нет - стоит.
                if (m_Roam.IsStartAway)
                {
                    NpcNavigation.Halt(agent);

                    if (!m_IsHolding)
                    {
                        m_IsHolding = true;
                        blackboard.Controller.LogDebug($"бродит: {m_Roam.LastPickKind} - стоит");
                    }
                }

                return;
            }

            m_IsHolding = false;

            NpcNavigation.SetSpeed(agent, blackboard.Definition.PatrolSpeed);
            NpcNavigation.SetStopped(agent, false);
            NpcNavigation.TrySetDestination(agent, m_Place);
            blackboard.Controller.LogDebug($"бродит: {(m_IsAway ? "уходит дальше" : "рядом с игроком")}, место в " +
                                           $"{Vector3.Distance(m_Place, blackboard.Self.position):0} м" +
                                           (string.IsNullOrEmpty(m_Roam.LastPickKind) ? "" : $" ({m_Roam.LastPickKind})"));
        }

        /// <summary>Отлучка после загрузки, бот стоит на паузе: раз в Check Interval - место всё ещё годится.</summary>
        private bool IsStartSpotLost(NpcBlackboard blackboard, float deltaTime)
        {
            if (!m_Roam.IsStartAway)
            {
                return false;
            }

            m_CheckTimer -= deltaTime;

            if (m_CheckTimer > 0f)
            {
                return false;
            }

            m_CheckTimer = m_Settings.CheckInterval;
            return !m_Roam.IsStartRouteStillHidden(blackboard, blackboard.Self.position);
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
