using Game.Scripts.Contracts;
using Game.Scripts.Hiding.Runtime.Interfaces;
using Game.Scripts.NPC.Runtime.Core;
using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.Shadow
{
    /// <summary>
    /// Осмотр одного шкафа ElevatorShadow: подойти к месту перед дверцей (точка шкафа, 1,15 м), повернуться лицом, открыть
    /// (Locker_Open, дверцу крутит кривая угла по секундам клипа), заглянуть (Locker_Look), закрыть (Locker_Close). Игрок
    /// внутри: на Kill Look Time заглядывания его вытаскивает к месту убийства (IPlayerHidingControl.PullOut) и убивает
    /// штатно (NpcController.ApplyAttack, клип убийства и затемнение - как у остальных). Клипов у шкафа в аниматоре нет -
    /// дверца по времени, заглядывает ClawFan.
    /// </summary>
    public sealed class ShadowLockerInspection
    {
        private const float ArriveDistance = 0.15f;
        private const float NearArriveDistance = 0.6f;
        private const float FacedDegrees = 4f;
        private const float WaitDoorSeconds = 3f;
        private const float ApproachStoppingDistance = 0.05f;
        private const float PullTimeoutExtra = 1f;
        private const float FallbackOpenAngle = 110f;

        public enum Result
        {
            Running,
            Done,
            Skipped,
            Killed
        }

        private enum Phase
        {
            Approach,
            Face,
            Open,
            Look,
            Pull,
            Close
        }

        private readonly ShadowSettingsSO m_Settings;
        private readonly IPlayerHidingControl m_Hiding;
        private readonly IPlayerCapture m_Capture;
        private readonly Animator m_Animator;
        private IHidingLocker m_Locker;
        private Phase m_Phase;
        private float m_Time;
        private float m_PhaseSeconds;
        private bool m_HasClip;
        private bool m_IsSoundPlayed;
        private bool m_IsHoldingDoor;
        private float m_SavedStoppingDistance = -1f;

        public ShadowLockerInspection(ShadowSettingsSO settings, IPlayerHidingControl hiding, IPlayerCapture capture, Animator animator)
        {
            m_Settings = settings;
            m_Hiding = hiding;
            m_Capture = capture;
            m_Animator = animator;
        }

        public IHidingLocker Locker => m_Locker;

        /// <summary>Дверца открыта, а внутри игрок, или его уже вытаскивают: бот ни на что не отвлекается.</summary>
        public bool IsCommitted => m_Locker != null && (m_Phase == Phase.Pull || (m_IsHoldingDoor && IsPlayerInside));

        /// <summary>Сколько раз бот открыл шкаф, где сидел игрок (для отладки и расчёта).</summary>
        public int PlayerLockerOpened { get; private set; }

        /// <summary>Сколько шкафов бот открыл всего.</summary>
        public int OpenedCount { get; private set; }

        private bool IsPlayerInside => m_Locker != null && m_Hiding != null && m_Hiding.Locker == m_Locker && m_Locker.IsPlayerInside;

        public void Begin(NpcBlackboard blackboard, IHidingLocker locker)
        {
            m_Locker = locker;
            m_IsHoldingDoor = false;
            StartPhase(Phase.Approach, m_Settings.ApproachTimeout);
            var agent = blackboard.Agent;

            if (agent != null)
            {
                if (m_SavedStoppingDistance < 0f)
                {
                    m_SavedStoppingDistance = agent.stoppingDistance;
                }

                agent.stoppingDistance = ApproachStoppingDistance;
            }

            NpcNavigation.SetSpeed(agent, blackboard.Definition.SearchSpeed);
            NpcNavigation.SetStopped(agent, false);
            NpcNavigation.TrySetDestination(agent, locker.MonsterPoint);
            blackboard.Controller.LogDebug($"идёт осмотреть шкаф {locker.Transform.name}");
        }

        public Result Tick(NpcBlackboard blackboard, float deltaTime)
        {
            if (!IsAlive(m_Locker))
            {
                Stop(blackboard);
                return Result.Skipped;
            }

            m_Time += deltaTime;

            switch (m_Phase)
            {
                case Phase.Approach:
                    return TickApproach(blackboard);
                case Phase.Face:
                    return TickFace(blackboard, deltaTime);
                case Phase.Open:
                    return TickOpen(blackboard);
                case Phase.Look:
                    return TickLook(blackboard);
                case Phase.Pull:
                    return TickPull(blackboard);
                default:
                    return TickClose(blackboard);
            }
        }

        /// <summary>Осмотр прерван (погоня, команда): дверца закрывается сама, агент - как был.</summary>
        public void Stop(NpcBlackboard blackboard)
        {
            if (m_IsHoldingDoor && IsAlive(m_Locker))
            {
                m_Locker.EndInspect(true);
            }

            m_IsHoldingDoor = false;
            RestoreAgent(blackboard);
            m_Locker = null;
        }

        private Result TickApproach(NpcBlackboard blackboard)
        {
            var offset = m_Locker.MonsterPoint - blackboard.Self.position;
            offset.y = 0f;
            float distance = offset.magnitude;

            if (distance <= ArriveDistance || (distance < NearArriveDistance && NpcNavigation.HasArrived(blackboard.Agent, 0.05f)))
            {
                NpcNavigation.Halt(blackboard.Agent);
                StartPhase(Phase.Face, WaitDoorSeconds);
                return Result.Running;
            }

            if (m_Time < m_PhaseSeconds)
            {
                return Result.Running;
            }

            blackboard.Controller.LogDebug($"не дошёл до шкафа {m_Locker.Transform.name} - пропускает");
            Stop(blackboard);
            return Result.Skipped;
        }

        private Result TickFace(NpcBlackboard blackboard, float deltaTime)
        {
            var self = blackboard.Self;
            var target = m_Locker.MonsterRotation;
            self.rotation = Quaternion.RotateTowards(self.rotation, target, m_Settings.FaceSpeed * deltaTime);

            if (Quaternion.Angle(self.rotation, target) > FacedDegrees)
            {
                return Result.Running;
            }

            if (!m_Locker.TryBeginInspect())
            {
                // Дверцу сейчас двигает игрок или осматривает другой - ждёт немного.
                if (m_Time < m_PhaseSeconds)
                {
                    return Result.Running;
                }

                Stop(blackboard);
                return Result.Skipped;
            }

            m_IsHoldingDoor = true;
            var point = m_Locker.MonsterPoint;
            var agent = blackboard.Agent;

            if (agent != null && agent.isOnNavMesh)
            {
                agent.Warp(new Vector3(point.x, self.position.y, point.z));
            }

            self.rotation = target;
            OpenedCount++;

            if (IsPlayerInside)
            {
                PlayerLockerOpened++;
            }

            m_HasClip = PlayState(blackboard, m_Settings.OpenState);
            StartPhase(Phase.Open, m_HasClip ? m_Settings.OpenSeconds : m_Settings.FallbackDoorSeconds);
            blackboard.Controller.LogDebug($"открывает шкаф {m_Locker.Transform.name}{(IsPlayerInside ? " - там игрок" : "")}" +
                                           (m_HasClip ? "" : $" (нет клипа {m_Settings.OpenState})"));

            if (!m_HasClip)
            {
                m_Locker.PlayOpenSound(true);
                m_IsSoundPlayed = true;
            }

            return Result.Running;
        }

        private Result TickOpen(NpcBlackboard blackboard)
        {
            float angle = m_HasClip ? m_Settings.OpenAngle(m_Time) : FallbackOpenAngle * Mathf.Clamp01(m_Time / m_PhaseSeconds);
            m_Locker.SetDoorAngle(angle);

            if (!m_IsSoundPlayed && m_Time >= m_Settings.OpenSoundTime)
            {
                m_IsSoundPlayed = true;
                m_Locker.PlayOpenSound(true);
            }

            if (m_Time < m_PhaseSeconds)
            {
                return Result.Running;
            }

            m_HasClip = PlayState(blackboard, m_Settings.LookState);

            if (!m_HasClip)
            {
                PlayState(blackboard, m_Settings.FallbackLookState);
            }

            StartPhase(Phase.Look, m_HasClip ? m_Settings.LookSeconds : m_Settings.FallbackLookSeconds);
            return Result.Running;
        }

        private Result TickLook(NpcBlackboard blackboard)
        {
            float killTime = m_HasClip ? m_Settings.KillLookTime : m_Settings.FallbackKillTime;

            if (IsPlayerInside && m_Time >= killTime && !blackboard.Controller.IsPlayerCaptured)
            {
                StartPull(blackboard);
                return Result.Running;
            }

            if (m_Time < m_PhaseSeconds)
            {
                return Result.Running;
            }

            m_HasClip = PlayState(blackboard, m_Settings.CloseState);
            StartPhase(Phase.Close, m_HasClip ? m_Settings.CloseSeconds : m_Settings.FallbackDoorSeconds);
            return Result.Running;
        }

        // Игрока - к месту убийства перед ботом (на расстоянии клипа убийства), лицом к боту.
        private void StartPull(NpcBlackboard blackboard)
        {
            var self = blackboard.Self;
            var feet = self.position + self.forward * KillDistance(blackboard);
            feet.y = m_Locker.Transform.position.y;
            m_Hiding.PullOut(feet, Quaternion.LookRotation(-self.forward, Vector3.up), m_Settings.PullSeconds);
            StartPhase(Phase.Pull, m_Settings.PullSeconds + PullTimeoutExtra);
            blackboard.Controller.LogDebug($"нашёл игрока в шкафу {m_Locker.Transform.name} - вытаскивает");
        }

        private Result TickPull(NpcBlackboard blackboard)
        {
            if (m_Hiding.IsMoving && m_Time < m_PhaseSeconds)
            {
                return Result.Running;
            }

            // Дверца остаётся открытой: дальше убийство и возврат к сохранению.
            var locker = m_Locker;
            locker.EndInspect(false);
            m_IsHoldingDoor = false;
            RestoreAgent(blackboard);
            m_Locker = null;

            if (m_Capture != null && m_Capture.IsCaptured)
            {
                blackboard.Controller.LogDebug($"игрока уже держит другой - убийство из шкафа {locker.Transform.name} отменено");
                return Result.Done;
            }

            blackboard.Controller.ApplyAttack();
            return Result.Killed;
        }

        private Result TickClose(NpcBlackboard blackboard)
        {
            float angle = m_HasClip ? m_Settings.CloseAngle(m_Time) : FallbackOpenAngle * (1f - Mathf.Clamp01(m_Time / m_PhaseSeconds));
            m_Locker.SetDoorAngle(angle);
            float slamTime = m_HasClip ? m_Settings.SlamTime : m_PhaseSeconds;

            if (!m_IsSoundPlayed && m_Time >= slamTime)
            {
                m_IsSoundPlayed = true;
                m_Locker.PlaySlamSound();
            }

            if (m_Time < m_PhaseSeconds)
            {
                return Result.Running;
            }

            m_Locker.EndInspect(true);
            m_IsHoldingDoor = false;
            RestoreAgent(blackboard);
            blackboard.Controller.LogDebug($"закрыл шкаф {m_Locker.Transform.name}");
            m_Locker = null;
            return Result.Done;
        }

        private void StartPhase(Phase phase, float seconds)
        {
            m_Phase = phase;
            m_Time = 0f;
            m_PhaseSeconds = seconds;
            m_IsSoundPlayed = false;
        }

        // Состояние аниматора по имени: есть - играет (со звуком по тому же ключу из профиля звуков), нет - false.
        private bool PlayState(NpcBlackboard blackboard, string state)
        {
            if (string.IsNullOrEmpty(state) || m_Animator == null || !m_Animator.HasState(0, Animator.StringToHash(state)))
            {
                return false;
            }

            blackboard.Controller.PlayAnimationSound(state);
            return true;
        }

        private float KillDistance(NpcBlackboard blackboard)
        {
            var profile = blackboard.Definition != null ? blackboard.Definition.AnimationProfile : null;

            if (profile != null)
            {
                var clips = profile.KillClips;

                for (int i = 0; i < clips.Count; i++)
                {
                    if (clips[i].IsUsed && clips[i].Distance > 0f)
                    {
                        return clips[i].Distance;
                    }
                }
            }

            return m_Settings.KillDistance;
        }

        private void RestoreAgent(NpcBlackboard blackboard)
        {
            if (blackboard.Agent != null && m_SavedStoppingDistance >= 0f)
            {
                blackboard.Agent.stoppingDistance = m_SavedStoppingDistance;
            }

            m_SavedStoppingDistance = -1f;
            NpcNavigation.SetStopped(blackboard.Agent, false);
        }

        private static bool IsAlive(IHidingLocker locker)
        {
            return locker is Object unityObject && unityObject != null;
        }
    }
}
