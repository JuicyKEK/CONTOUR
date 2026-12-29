using System;
using Game.Scripts.NPC.Behaviours.Common;
using Game.Scripts.NPC.Runtime.Core;
using Game.Scripts.NPC.Runtime.States;
using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.FlatPanelMan
{
    /// <summary>
    /// Идёт, пока игрок его не видит: игрок в складе - к нему, ушёл или спрятался - обратно на своё место. Увидел - в тот же миг
    /// замирает в той же позе, посреди шага. Дошёл вплотную, и на него всё не смотрят - хватает. Со своего места трогается, когда
    /// вышел из позы плиты.
    /// </summary>
    public class FlatPanelManCreepState : NpcState
    {
        private const float RepathInterval = 0.25f;
        private const float FaceDegreesPerSecond = 360f;

        private readonly FlatPanelManSight m_Sight;
        private readonly FlatPanelManSettingsSO m_Settings;
        private readonly NpcHome m_Home;
        private readonly FlatPanelManPose m_Pose;
        private readonly Func<bool> m_IsPlayerInYard;
        private readonly Func<bool> m_IsHeld;
        private bool m_IsFrozen;
        private bool m_IsGoingHome;
        private float m_RiseTime;
        private float m_RepathTime;
        private float m_GrabTime;

        /// <param name="isPlayerInYard">Игрок в складе и не спрятан.</param>
        /// <param name="isHeld">Игрока держит другой монстр или у него отнято управление: стоять и ждать.</param>
        public FlatPanelManCreepState(FlatPanelManSight sight, FlatPanelManSettingsSO settings, NpcHome home, FlatPanelManPose pose,
            Func<bool> isPlayerInYard, Func<bool> isHeld)
        {
            m_Sight = sight;
            m_Settings = settings;
            m_Home = home;
            m_Pose = pose;
            m_IsPlayerInYard = isPlayerInYard;
            m_IsHeld = isHeld;
        }

        public override NpcStateId Id => NpcStateId.Approach;

        public override void Enter(NpcBlackboard blackboard)
        {
            m_Home.Leave();
            m_GrabTime = 0f;
            NpcNavigation.SetSpeed(blackboard.Agent, m_Settings.CreepSpeed);
            SetFrozen(blackboard, false);
            m_RiseTime = m_Pose.Rise();
        }

        public override NpcStateId? Tick(NpcBlackboard blackboard, float deltaTime)
        {
            bool isFrozen = m_IsHeld() || m_Sight.UnseenSeconds < m_Settings.ResumeSeconds;

            if (isFrozen != m_IsFrozen)
            {
                SetFrozen(blackboard, isFrozen);
            }

            if (isFrozen)
            {
                m_GrabTime = 0f;
                return null;
            }

            if (m_RiseTime > 0f)
            {
                m_RiseTime -= deltaTime;
                return null;
            }

            m_RepathTime -= deltaTime;
            bool isGoingHome = !m_IsPlayerInYard();

            // Другая цель - путь сразу новый: «дошёл» по старому пути значило бы, что он уже на месте.
            if (isGoingHome != m_IsGoingHome)
            {
                m_IsGoingHome = isGoingHome;
                m_RepathTime = 0f;
            }

            return isGoingHome ? GoHome(blackboard) : GoToPlayer(blackboard, deltaTime);
        }

        public override void Exit(NpcBlackboard blackboard)
        {
            SetFrozen(blackboard, false);
        }

        private NpcStateId? GoToPlayer(NpcBlackboard blackboard, float deltaTime)
        {
            MoveTo(blackboard, blackboard.PlayerTransform.position);

            if (!NpcChaseState.CanAttack(blackboard) || !blackboard.Controller.HasClearLineToPlayer())
            {
                m_GrabTime = 0f;
                return null;
            }

            NpcNavigation.FaceTowards(blackboard.Self, blackboard.PlayerTransform.position, FaceDegreesPerSecond, deltaTime);
            m_GrabTime += deltaTime;
            return m_GrabTime >= m_Settings.GrabSeconds ? NpcStateId.Attack : null;
        }

        private NpcStateId? GoHome(NpcBlackboard blackboard)
        {
            m_GrabTime = 0f;
            MoveTo(blackboard, m_Home.Position);

            if (!NpcNavigation.HasArrived(blackboard.Agent))
            {
                return null;
            }

            // Последние сантиметры и поворот - сразу: этого никто не видит.
            blackboard.Agent.Warp(m_Home.Position);
            blackboard.Self.rotation = m_Home.Rotation;
            m_Home.Arrive();
            return NpcStateId.Idle;
        }

        private void MoveTo(NpcBlackboard blackboard, Vector3 target)
        {
            if (m_RepathTime <= 0f)
            {
                m_RepathTime = RepathInterval;
                NpcNavigation.TrySetDestination(blackboard.Agent, target);
            }
        }

        private void SetFrozen(NpcBlackboard blackboard, bool isFrozen)
        {
            m_IsFrozen = isFrozen;
            m_RepathTime = 0f;
            m_Pose.SetFrozen(isFrozen);

            if (isFrozen)
            {
                NpcNavigation.Halt(blackboard.Agent);
            }
            else
            {
                NpcNavigation.SetStopped(blackboard.Agent, false);
            }
        }
    }
}
