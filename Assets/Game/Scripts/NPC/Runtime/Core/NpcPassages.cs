using Game.Scripts.NPC.Runtime.Data;
using Game.Scripts.NPC.Runtime.Interfaces;
using UnityEngine;

namespace Game.Scripts.NPC.Runtime.Core
{
    /// <summary>
    /// Проходы бота, во время которых состояние поведения ждёт: дверной проём и перелезание ведут анимации, обычную связь
    /// NavMesh бот проходит своим ходом. Здесь - какой из них идёт сейчас и с какой скоростью движется бот.
    /// </summary>
    public sealed class NpcPassages
    {
        private readonly NpcBlackboard m_Blackboard;
        private readonly NpcAnimatorDriver m_AnimatorDriver;
        private readonly NpcDoorwayTraversal m_Doorway;
        private readonly NpcClimbLinkTraversal m_Climb;
        private readonly NpcNavMeshLinkWalk m_LinkWalk;

        public NpcPassages(NpcBlackboard blackboard, NpcAnimatorDriver animatorDriver, NpcDoorwayTraversal doorway,
            NpcClimbLinkTraversal climb, NpcNavMeshLinkWalk linkWalk)
        {
            m_Blackboard = blackboard;
            m_AnimatorDriver = animatorDriver;
            m_Doorway = doorway;
            m_Climb = climb;
            m_LinkWalk = linkWalk;
        }

        /// <summary>Бот сейчас в проходе.</summary>
        public bool IsActive => m_Doorway.IsActive || m_Climb.IsActive || m_LinkWalk.IsActive;

        /// <summary>С какой скоростью агент хочет идти (м/с). Стоит или в проходе - 0.</summary>
        public float DesiredSpeed
        {
            get
            {
                var agent = m_Blackboard.Agent;

                if (IsActive || !NpcNavigation.IsReady(agent) || agent.isStopped)
                {
                    return 0f;
                }

                // Цель сменилась на ходу: путь к новой ещё считается, но бот не останавливался.
                if (agent.pathPending)
                {
                    return agent.speed;
                }

                var velocity = agent.desiredVelocity;
                velocity.y = 0f;
                return velocity.magnitude;
            }
        }

        /// <summary>
        /// Продолжить проход или начать новый, если бот до него дошёл. False - прохода нет, бота ведёт состояние поведения.
        /// </summary>
        public bool TryTick(NpcAnimationProfileSO profile, bool useDoorwayAnimations, bool walkNavMeshLinks, float deltaTime)
        {
            if (m_Doorway.IsActive || useDoorwayAnimations && m_Doorway.TryStart(m_Blackboard, profile, m_AnimatorDriver))
            {
                m_Doorway.Tick(m_Blackboard, deltaTime);
                return true;
            }

            if (m_Climb.IsActive || m_Climb.TryStart(m_Blackboard, profile as INpcClimbAnimations, m_AnimatorDriver))
            {
                m_Climb.Tick(m_Blackboard, m_AnimatorDriver, deltaTime);
                return true;
            }

            if (m_LinkWalk.IsActive || walkNavMeshLinks && m_LinkWalk.TryStart(m_Blackboard))
            {
                m_LinkWalk.Tick(m_Blackboard, deltaTime);
                return true;
            }

            return false;
        }

        /// <summary>
        /// Скорость бота для аниматора (м/с). Вызывать раз в кадр.
        /// </summary>
        public float GetSpeed(float deltaTime)
        {
            var agent = m_Blackboard.Agent;
            float speed = 0f;

            // В проёме бота ведёт клип прохода, а не агент: скорости для аниматора нет.
            if (NpcNavigation.IsReady(agent) && !m_Doorway.IsActive)
            {
                var velocity = agent.velocity;
                velocity.y = 0f;
                speed = velocity.magnitude;
            }

            // Перед перелезанием агент стоит, бот сам доходит до начала связи: скорость для аниматора - его.
            if (m_Climb.IsActive)
            {
                return m_Climb.MoveSpeed;
            }

            if (m_LinkWalk.IsMoving)
            {
                return m_LinkWalk.MoveSpeed;
            }

            return m_Climb.SpeedAfterClimb(agent, speed, deltaTime);
        }

        /// <summary>
        /// Проём и перелезание кончаются сразу, там, где бот стоит: пришла другая команда или бота переставили.
        /// </summary>
        public void FinishClips()
        {
            m_Doorway.Finish(m_Blackboard);
            m_Climb.Finish(m_Blackboard);
        }

        /// <summary>
        /// Любой проход кончается сразу: игрок рядом, бот его хватает.
        /// </summary>
        public void FinishToGrab()
        {
            if (!IsActive)
            {
                return;
            }

            m_Blackboard.Controller.LogDebug("игрок рядом - проход прерван, хватает");
            FinishClips();
            m_LinkWalk.Finish(m_Blackboard);
        }
    }
}
