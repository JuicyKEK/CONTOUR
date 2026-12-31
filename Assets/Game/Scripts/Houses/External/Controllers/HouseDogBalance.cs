using Game.Scripts.Houses.Runtime.Core;
using Game.Scripts.Houses.Runtime.Data;
using Game.Scripts.Houses.Runtime.Interfaces;
using Game.Scripts.NPC.Behaviours.Common.Controllers;
using Game.Scripts.NPC.Runtime.Core;
using JuicyDI;
using JuicyDI.Attributes;
using UnityEngine;

namespace Game.Scripts.Houses.Controllers
{
    /// <summary>
    /// Собака в подвешенном доме: дом сильно качнуло - она останавливается, держит равновесие и её сносит по наклону; качка
    /// ослабла - снова бежит за игроком. Остальное поведение - обычное, NpcController: стоит она действием на месте
    /// (PlayAction), дальше - погоня. Стояла спокойно - после качки снова стоит спокойно. Чужое действие - вход по сюжету,
    /// убийство игрока - качка не прерывает.
    /// </summary>
    [JDIMonoController]
    [DisallowMultipleComponent]
    public class HouseDogBalance : NpcBehaviourModule, IUpdateSequence
    {
        [SerializeField] private HouseDogBalanceSettingsSO m_Settings;
        [SerializeField] private Animator m_Animator;

        // Собака может стоять и на сцене без качки (витрина).
        [Inject(IsOptional = true)] private IHouseSway m_Sway;

        private int m_TiltHash;
        private Vector3 m_SkidVelocity;
        private float m_SkidTime;
        private float m_SteadyUntil;
        private NpcStateId m_NextState;

        /// <summary>Держит равновесие (для проверок).</summary>
        public bool IsBalancing { get; private set; }

        private bool IsPerforming => Npc.CurrentState == NpcStateId.Perform;
        private bool IsStarting => Blackboard.PerformKey == m_Settings.StartKey;
        private bool IsBusy => IsPerforming && !IsStarting && Blackboard.PerformKey != m_Settings.EndKey;

        private void OnEnable()
        {
            Steady();
        }

        protected override void RegisterOwnStates(NpcStateMachine stateMachine, NpcBlackboard blackboard)
        {
            m_TiltHash = Animator.StringToHash(m_Settings.TiltParameter);
            m_Animator.SetFloat(m_Settings.SpeedParameter, m_Settings.LoopSpeed);
        }

        public void CustomUpdate()
        {
            if (m_Sway == null || !isActiveAndEnabled || !Npc.IsInitialized)
            {
                return;
            }

            if (!IsBalancing)
            {
                if (IsBusy)
                {
                    Steady();
                }
                else if (m_Sway.Degrees > m_Settings.LoseDegrees && Time.time >= m_SteadyUntil && !Npc.IsPlayerCaptured)
                {
                    LoseBalance();
                }

                return;
            }

            // Команда сюжета пришла раньше, чем качка ослабла, - собака уже занята ей.
            if (!IsPerforming || !IsStarting)
            {
                StopBalancing();
                return;
            }

            if (m_Sway.Degrees < m_Settings.RegainDegrees)
            {
                StopBalancing();
                Npc.PlayAction(m_Settings.EndKey, m_Settings.EndSeconds, m_NextState);
                return;
            }

            m_Animator.SetFloat(m_TiltHash, Mathf.InverseLerp(m_Settings.RegainDegrees, m_Settings.HardDegrees, m_Sway.Degrees));
            Slide();
        }

        private void Steady()
        {
            m_SteadyUntil = Time.time + m_Settings.EnterSeconds;
        }

        private void LoseBalance()
        {
            bool isCalm = Npc.CurrentState == Blackboard.CalmState && !Npc.IsHunting;
            m_NextState = isCalm ? Blackboard.CalmState : NpcStateId.Chase;
            m_SkidVelocity = NpcNavigation.IsReady(Npc.Agent) ? Npc.Agent.velocity : Vector3.zero;
            m_SkidTime = 0f;
            IsBalancing = true;
            Npc.PlayAction(m_Settings.StartKey, 0f);
            // Обычный переход в действие длиннее: лапы разъезжаются резче.
            m_Animator.CrossFadeInFixedTime(m_Settings.StartKey, m_Settings.StartFade, 0);
        }

        private void StopBalancing()
        {
            IsBalancing = false;
            // Скрежет когтей - по кругу: сам он стих бы, только если у нового действия есть свой круг.
            Npc.StopActionLoops();
        }

        private void Slide()
        {
            if (!NpcNavigation.IsReady(Npc.Agent))
            {
                return;
            }

            m_SkidTime += Time.deltaTime;
            var skid = m_SkidVelocity * Mathf.Clamp01(1f - m_SkidTime / m_Settings.SkidSeconds);
            var slide = SwayRotation.ToLean(m_Sway.Upright) * m_Settings.SlideSpeedPerDegree;
            Npc.Agent.Move((skid + slide) * Time.deltaTime);
        }
    }
}
