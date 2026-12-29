using Game.Scripts.NPC.Runtime.Core;
using Game.Scripts.NPC.Runtime.States;
using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.Flesh
{
    /// <summary>
    /// Атака Flesh_3 (подменяет Attack) - штатная: тип бота «Убийство», захват сразу. Погоня отдала захват через низкое
    /// укрытие (FleshReach) - штатная атака в момент захвата ещё раз сверяет расстояние с Catch Distance типа бота; на этот тик
    /// ей отдаётся расстояние не больше Catch Distance, если игрок не дальше Reach Over Distance. Catch Distance типа бота и
    /// общий код атаки не меняются; обычный захват - как у всех. Захват через укрытие играет свою анимацию (Reach Over Key,
    /// LungeOver), отводит бота назад (FleshGrabRecoil) и переносит игрока над укрытием (FleshGrabLift).
    /// Есть клип убийства (FleshKill) - игрок схвачен в начале рывка, а штатное убийство начинается, когда рывок дошёл до
    /// кадра, с которого его продолжает клип (Kill From Grab / Kill From Over); нет клипа - убийство в начале атаки, как раньше.
    /// </summary>
    public class FleshAttackState : NpcAttackState
    {
        // Как у штатной атаки: игрок дальше Catch Distance на столько - уже не схватить.
        private const float ReachTolerance = 0.6f;
        private const float FaceDegreesPerSecond = 540f;
        // Отход и перенос игрока ещё идут - убийство ждёт их конца, но не дольше этого.
        private const float CarryWaitLimit = 0.5f;

        private readonly FleshReach m_Reach;
        private readonly FleshGrabRecoil m_Recoil;
        private readonly FleshGrabLift m_Lift;
        private readonly FleshKill m_Kill;
        private readonly string m_ReachOverKey;
        private readonly FleshHuntSettingsSO m_Settings;
        private bool m_IsKillClip;
        private bool m_IsHolding;
        private bool m_IsKilling;
        private float m_Time;
        private float m_KillAt;

        public FleshAttackState(FleshReach reach, FleshGrabRecoil recoil, FleshGrabLift lift, FleshKill kill, FleshHuntSettingsSO settings)
        {
            m_Reach = reach;
            m_Recoil = recoil;
            m_Lift = lift;
            m_Kill = kill;
            m_Settings = settings;
            m_ReachOverKey = settings.ReachOverKey;
        }

        public override void Enter(NpcBlackboard blackboard)
        {
            base.Enter(blackboard);
            m_IsKillClip = m_Kill.IsReady(blackboard);
            m_IsHolding = false;
            m_IsKilling = false;
            m_Time = 0f;
            m_KillAt = m_Reach.IsGrabbingOver ? m_Settings.KillFromOver : m_Settings.KillFromGrab;

            if (!m_Reach.IsGrabbingOver)
            {
                return;
            }

            if (!string.IsNullOrEmpty(m_ReachOverKey))
            {
                blackboard.Controller.PlayAnimationSound(m_ReachOverKey);
            }

            m_Recoil.Begin(blackboard);
            m_Lift.Begin(blackboard);
        }

        public override NpcStateId? Tick(NpcBlackboard blackboard, float deltaTime)
        {
            if (m_IsKillClip)
            {
                return TickKillClip(blackboard, deltaTime);
            }

            if (!m_Reach.IsGrabbingOver)
            {
                return base.Tick(blackboard, deltaTime);
            }

            float distance = blackboard.DistanceToPlayer;

            if (distance <= m_Reach.ReachOverDistance)
            {
                blackboard.DistanceToPlayer = Mathf.Min(distance, blackboard.Definition.CatchDistance);
            }

            var next = base.Tick(blackboard, deltaTime);
            blackboard.DistanceToPlayer = distance;
            return next;
        }

        public override void Exit(NpcBlackboard blackboard)
        {
            base.Exit(blackboard);
            m_Reach.EndGrabOver();

            // Бота перебили во время рывка - схваченного в его начале игрока отпускаем.
            if (m_IsHolding && !m_IsKilling)
            {
                blackboard.Controller.ReleaseCapturedPlayer();
            }

            m_IsHolding = false;
        }

        // Рывок до кадра, с которого его продолжает клип убийства; дальше - штатное убийство и клип с этого кадра.
        private NpcStateId? TickKillClip(NpcBlackboard blackboard, float deltaTime)
        {
            var controller = blackboard.Controller;

            if (!m_IsHolding)
            {
                float reach = m_Reach.IsGrabbingOver ? m_Reach.ReachOverDistance : blackboard.Definition.CatchDistance + ReachTolerance;

                if (blackboard.DistanceToPlayer > reach || controller.IsPlayerCaptured || !m_Kill.TryHold(blackboard.Self))
                {
                    return NpcStateId.Chase;
                }

                m_IsHolding = true;
                controller.LogDebug($"схватил игрока - убийство клипом через {m_KillAt:0.00} с");
                return null;
            }

            m_Time += deltaTime;

            if (blackboard.PlayerTransform != null)
            {
                NpcNavigation.FaceTowards(blackboard.Self, blackboard.PlayerTransform.position, FaceDegreesPerSecond, deltaTime);
            }

            bool isCarrying = m_Recoil.IsActive || m_Lift.IsActive;

            if (m_Time < m_KillAt || isCarrying && m_Time < m_KillAt + CarryWaitLimit)
            {
                return null;
            }

            // Убийство меняет состояние бота (Perform) прямо из ApplyAttack - выход отсюда игрока уже не отпускает.
            m_IsKilling = true;
            float heightBefore = blackboard.Self.position.y;
            controller.ApplyAttack();

            if (controller.CurrentState == NpcStateId.Attack)
            {
                // Убийство не началось (бот ждёт загрузки или занят сюжетом) - игрока отпускаем.
                m_IsKilling = false;
                controller.LogDebug("убийство не началось - отпустил игрока");
                return NpcStateId.Chase;
            }

            if (m_Kill.ContinueClip(blackboard, heightBefore))
            {
                controller.LogDebug($"убийство клипом '{m_Settings.KillState}' с {m_Settings.KillEntryTime:0.00} с клипа, " +
                                    $"корень на высоте {blackboard.Self.position.y:0.00} м");
            }

            return null;
        }
    }
}
