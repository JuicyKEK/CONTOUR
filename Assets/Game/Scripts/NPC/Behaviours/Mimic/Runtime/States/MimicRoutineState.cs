using System;
using Game.Scripts.NPC.Runtime.Core;
using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.Mimic
{
    /// <summary>
    /// Спокойный мимик (подменяет Wander): крутит действия, похожие на человеческие, и из зала не выходит. Игрок у него на виду
    /// делает не то - показывает, что тот ошибается (MimicWrongState).
    /// </summary>
    public class MimicRoutineState : NpcState
    {
        // Медленнее этого аниматор считает бота стоящим.
        private const float SlowestStep = 0.2f;

        private readonly MimicRoutine m_Routine;
        private readonly MimicAnger m_Anger;
        private readonly MimicHall m_Hall;
        private readonly MimicSettingsSO m_Settings;
        private readonly MimicAnimations m_Animations;
        private readonly Func<bool> m_IsPlayerSeen;

        public MimicRoutineState(MimicRoutine routine, MimicAnger anger, MimicHall hall, MimicSettingsSO settings,
            MimicAnimations animations, Func<bool> isPlayerSeen)
        {
            m_Routine = routine;
            m_Anger = anger;
            m_Hall = hall;
            m_Settings = settings;
            m_Animations = animations;
            m_IsPlayerSeen = isPlayerSeen;
        }

        public override NpcStateId Id => NpcStateId.Wander;

        public override void Enter(NpcBlackboard blackboard)
        {
            NpcNavigation.Halt(blackboard.Agent);
            m_Routine.Rest();
            Show(blackboard);
        }

        public override NpcStateId? Tick(NpcBlackboard blackboard, float deltaTime)
        {
            if (m_Anger.IsWarning)
            {
                return NpcStateId.Notice;
            }

            if (m_Routine.Tick(m_IsPlayerSeen(), deltaTime))
            {
                Show(blackboard);
            }

            if (m_Routine.Act.Kind == MimicActKind.Walk)
            {
                Walk(blackboard);
            }

            return null;
        }

        public override void Exit(NpcBlackboard blackboard)
        {
            blackboard.Controller.StopActionLoops();
            m_Animations.Stand();
            NpcNavigation.SetSpeed(blackboard.Agent, blackboard.Definition.PatrolSpeed);
            NpcNavigation.SetStopped(blackboard.Agent, false);
        }

        private void Show(NpcBlackboard blackboard)
        {
            var act = m_Routine.Act;

            switch (m_Routine.Phase)
            {
                case MimicActPhase.Rest:
                    blackboard.Controller.StopActionLoops();
                    m_Animations.Stand();
                    break;

                case MimicActPhase.In:
                    NpcNavigation.Halt(blackboard.Agent);

                    if (act.Kind == MimicActKind.Freeze)
                    {
                        m_Animations.PlayFromStep(act.InClip);
                    }
                    else if (act.IsInBackwards)
                    {
                        m_Animations.PlayBackwards(act.InClip, act.BackwardsInSoundKey);
                    }
                    else
                    {
                        m_Animations.Play(act.InClip);
                    }

                    break;

                case MimicActPhase.Loop when act.Kind == MimicActKind.Walk:
                    WalkOn(blackboard);
                    m_Animations.Walk(act.LoopClip);
                    break;

                case MimicActPhase.Loop:
                    m_Animations.Play(act.LoopClip);
                    break;

                case MimicActPhase.Out:
                    blackboard.Controller.StopActionLoops();
                    m_Animations.PlayEnd(act.OutClip);
                    break;
            }
        }

        // Трогается и останавливается вместе с анимацией.
        private void Walk(NpcBlackboard blackboard)
        {
            float blend = Mathf.Clamp01(m_Routine.PhaseElapsed / m_Settings.WalkBlendSeconds);

            if (!m_Routine.IsShown && blend >= 1f)
            {
                NpcNavigation.Halt(blackboard.Agent);
                return;
            }

            NpcNavigation.SetSpeed(blackboard.Agent, Mathf.Lerp(SlowestStep, blackboard.Definition.PatrolSpeed, m_Routine.IsShown ? blend : 1f - blend));

            if (m_Routine.IsShown && NpcNavigation.HasArrived(blackboard.Agent))
            {
                WalkOn(blackboard);
            }
        }

        private void WalkOn(NpcBlackboard blackboard)
        {
            if (!NpcNavigation.IsReady(blackboard.Agent)
                || !m_Hall.TryGetWalkPoint(blackboard.Agent, m_Settings.MinWalkDistance, m_Settings.WallGap, out var point))
            {
                return;
            }

            NpcNavigation.SetStopped(blackboard.Agent, false);
            NpcNavigation.TrySetDestination(blackboard.Agent, point);
        }
    }
}
