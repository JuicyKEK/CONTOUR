using Game.Scripts.NPC.Runtime.Core;
using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.CrabShell
{
    /// <summary>
    /// Спокойное состояние CrabShell (Patrol): лежит глыбой.
    ///  1. Начало сцены - сразу лежит там, где стоит. Потом, потеряв игрока, идёт шагом на случайное место лёжки (не прошлое),
    ///     разворачивается, как стоит точка, и сворачивается в глыбу (кусок ShellHide). Глыба молчит.
    ///  2. По дороге на ногах: увидел игрока штатным зрением - погоня; услышал - погоня на звук.
    ///  3. Лёжа: увидел стоящего игрока рядом или услышал шаги (CrabShellSenses.TryNotice) - встаёт: голова выглядывает
    ///     (предупреждение), выбирается из-под панциря и, если так задано, встаёт во весь рост, поворачиваясь к игроку; дальше погоня.
    ///     Заметил, пока сворачивался, - сразу на ноги и в погоню.
    /// </summary>
    public sealed class CrabShellRestState : NpcState
    {
        private enum Step
        {
            Walk,
            Turn,
            Lie,
            Wake
        }

        private const float TurnDoneDegrees = 4f;

        private readonly CrabShellSettingsSO m_Settings;
        private readonly CrabShellSenses m_Senses;
        private readonly CrabShellShell m_Shell;
        private readonly CrabShellRestPlaces m_Places;
        private Step m_Step;
        private Vector3 m_Target;
        private Quaternion m_TargetRotation;
        private bool m_HasDestination;
        private bool m_MutesVoice;
        // Лежал, когда вышел из состояния, и в каком кадре: бота выключили и включили (Reenter) - ложится на том же месте сразу.
        private bool m_WasLying;
        private int m_ExitFrame = -1;

        public CrabShellRestState(CrabShellSettingsSO settings, CrabShellSenses senses, CrabShellShell shell, CrabShellRestPlaces places)
        {
            m_Settings = settings;
            m_Senses = senses;
            m_Shell = shell;
            m_Places = places;
        }

        public override NpcStateId Id => NpcStateId.Patrol;

        /// <summary>Что делает сейчас (для отладки): идёт, лежит, встаёт.</summary>
        public string StepName => m_Step == Step.Lie || m_Step == Step.Wake ? m_Shell.StepName : m_Step.ToString();

        public override void Enter(NpcBlackboard blackboard)
        {
            if (m_Places.IsFirst)
            {
                m_Places.MarkFirstRest();
                LieDown(blackboard, true);
                return;
            }

            if (m_WasLying && m_ExitFrame == Time.frameCount)
            {
                LieDown(blackboard, true);
                return;
            }

            m_Places.PickNext(out m_Target, out m_TargetRotation, out string place);
            m_Step = Step.Walk;
            NpcNavigation.SetSpeed(blackboard.Agent, blackboard.Definition.PatrolSpeed);
            NpcNavigation.SetStopped(blackboard.Agent, false);
            m_HasDestination = NpcNavigation.TrySetDestination(blackboard.Agent, m_Target);
            blackboard.Controller.LogDebug($"идёт ложиться: {place}");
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
            // Ушёл из лёжки не сам (команда графа, выключили) - сразу на ноги.
            m_WasLying = m_Step == Step.Lie && m_Shell.IsLying;
            m_ExitFrame = Time.frameCount;
            m_Shell.StandNow();
            NpcNavigation.SetStopped(blackboard.Agent, false);
        }

        private NpcStateId? TickSensing(NpcBlackboard blackboard, float deltaTime)
        {
            switch (m_Step)
            {
                case Step.Walk:
                case Step.Turn:
                    return TickAwake(blackboard, deltaTime);
                case Step.Lie:
                    return TickLying(blackboard, deltaTime);
                default:
                    return TickWaking(blackboard, deltaTime);
            }
        }

        // На ногах: идёт к месту лёжки и разворачивается.
        private NpcStateId? TickAwake(NpcBlackboard blackboard, float deltaTime)
        {
            if (!m_Senses.IsPlayerOut && blackboard.CanSeePlayer && blackboard.PlayerTransform != null
                && m_Senses.IsInside(blackboard.PlayerTransform.position))
            {
                blackboard.Controller.LogDebug("по дороге на лёжку увидел игрока - погоня");
                return NpcStateId.Chase;
            }

            if (m_Senses.TryHear(blackboard))
            {
                blackboard.Controller.LogDebug("по дороге на лёжку услышал игрока - бежит на звук");
                return NpcStateId.Chase;
            }

            if (m_Step == Step.Walk)
            {
                if (!m_HasDestination)
                {
                    m_HasDestination = NpcNavigation.TrySetDestination(blackboard.Agent, m_Target);
                    return null;
                }

                if (!NpcNavigation.HasArrived(blackboard.Agent))
                {
                    return null;
                }

                NpcNavigation.Halt(blackboard.Agent);
                m_Step = Step.Turn;
            }

            var self = blackboard.Self;
            self.rotation = Quaternion.RotateTowards(self.rotation, m_TargetRotation, m_Settings.RestTurnSpeed * deltaTime);

            if (Quaternion.Angle(self.rotation, m_TargetRotation) <= TurnDoneDegrees)
            {
                LieDown(blackboard, false);
            }

            return null;
        }

        // Глыба: ложится или лежит и ждёт.
        private NpcStateId? TickLying(NpcBlackboard blackboard, float deltaTime)
        {
            // Лёг сразу при входе в состояние: голос состояния включается после входа - глушится здесь, до звуков этого кадра.
            if (m_MutesVoice)
            {
                m_MutesVoice = false;
                blackboard.Controller.StopVoice();
            }

            m_Shell.Tick(deltaTime);

            if (!m_Senses.TryNotice(blackboard, out string how))
            {
                return null;
            }

            if (m_Shell.IsTucking)
            {
                blackboard.Controller.LogDebug($"{how}, пока ложился, - сразу в погоню");
                m_Shell.StandNow();
                return NpcStateId.Chase;
            }

            blackboard.Controller.LogDebug($"{how} - встаёт ({m_Settings.WakeSeconds:0.##} с до погони)");
            m_Shell.WakeUp();
            m_Step = Step.Wake;
            return null;
        }

        // Встаёт: поворачивается к игроку, пока выбирается из-под панциря и встаёт; встал - погоня.
        private NpcStateId? TickWaking(NpcBlackboard blackboard, float deltaTime)
        {
            m_Shell.Tick(deltaTime);
            var player = blackboard.PlayerTransform;

            // Видит игрока, пока встаёт (штатное зрение или рядом) - запоминает, где он сейчас.
            if (player != null && !m_Senses.IsPlayerOut && blackboard.CanSeePlayer && m_Senses.IsInside(player.position))
            {
                blackboard.LastKnownPlayerPosition = player.position;
                blackboard.HasLastKnownPlayerPosition = true;
            }
            else
            {
                m_Senses.TryHear(blackboard);
            }

            if (m_Shell.IsTurning && blackboard.HasLastKnownPlayerPosition)
            {
                NpcNavigation.FaceTowards(blackboard.Self, blackboard.LastKnownPlayerPosition, m_Settings.WakeTurnSpeed, deltaTime);
            }

            return m_Shell.IsUp ? NpcStateId.Chase : null;
        }

        private void LieDown(NpcBlackboard blackboard, bool instantly)
        {
            NpcNavigation.Halt(blackboard.Agent);
            m_Shell.LieDown(instantly);
            m_Step = Step.Lie;
            // Глыба молчит: голос спокойного состояния стихает до смены состояния.
            blackboard.Controller.StopVoice();
            m_MutesVoice = instantly;
            blackboard.Controller.LogDebug(instantly ? "лежит глыбой" : "ложится глыбой");
        }
    }
}
