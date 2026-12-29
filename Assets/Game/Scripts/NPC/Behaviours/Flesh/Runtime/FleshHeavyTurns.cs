using System;
using Game.Scripts.NPC.Runtime.Core;
using UnityEngine;
using UnityEngine.AI;

namespace Game.Scripts.NPC.Behaviours.Flesh
{
    /// <summary>
    /// Бег тяжёлой туши (погоня и бег туда, где видел игрока последним): на прямой быстрее бегущего игрока; где путь
    /// поворачивает, теряет скорость, и его заносит по прежнему ходу - ход меняется не быстрее Turn Grip, а NavMesh
    /// держит его у стены. Игрок за углом отрывается. Разгон после поворота медленный (Acceleration). На время бега
    /// агенту ставятся свои скорость, разгон и поворот корпуса; после - прежние.
    /// </summary>
    public sealed class FleshHeavyTurns
    {
        // Медленнее этого (м/с) направление хода не берётся - бот почти стоит.
        private const float MinSpeed = 0.3f;

        private readonly FleshHuntSettingsSO m_Settings;
        private readonly Func<float> m_StraightSpeed;
        private float m_SavedAcceleration;
        private float m_SavedAngularSpeed;
        private float m_Straight;
        private bool m_IsActive;

        /// <param name="straightSpeed">Скорость на прямой, м/с (берётся в начале каждого бега).</param>
        public FleshHeavyTurns(FleshHuntSettingsSO settings, Func<float> straightSpeed)
        {
            m_Settings = settings;
            m_StraightSpeed = straightSpeed;
        }

        /// <summary>Насколько бот сейчас сбросил скорость на повороте: 0 - прямая, 1 - крутой поворот.</summary>
        public float Slowdown { get; private set; }

        /// <summary>Куда последний поворот со сбросом скорости: -1 - влево, 1 - вправо (для заноса в аниматоре).</summary>
        public float TurnSide { get; private set; } = 1f;

        public void Begin(NavMeshAgent agent)
        {
            if (agent == null)
            {
                return;
            }

            // Бег сменил бег (погоня - бег к месту) - прежние числа агента уже сохранены.
            if (!m_IsActive)
            {
                m_SavedAcceleration = agent.acceleration;
                m_SavedAngularSpeed = agent.angularSpeed;
            }

            m_Straight = m_StraightSpeed();
            m_IsActive = true;
            Slowdown = 0f;
        }

        public void Tick(NavMeshAgent agent)
        {
            if (!m_IsActive || agent == null)
            {
                return;
            }

            agent.angularSpeed = m_Settings.BodyTurnSpeed;

            if (!NpcNavigation.IsReady(agent) || !agent.hasPath)
            {
                Slowdown = 0f;
                agent.speed = m_Straight;
                agent.acceleration = m_Settings.Acceleration;
                return;
            }

            var velocity = agent.velocity;
            velocity.y = 0f;
            float speed = velocity.magnitude;
            var ahead = agent.steeringTarget - agent.transform.position;
            ahead.y = 0f;
            float angle = speed > MinSpeed && ahead.sqrMagnitude > 0.0001f ? Vector3.Angle(velocity, ahead) : 0f;

            // Скорость сбрасывается, только пока бот быстрее скорости поворота; медленнее - уже можно разгоняться.
            Slowdown = speed > m_Settings.TurnSpeed
                ? Mathf.InverseLerp(m_Settings.TurnStartAngle, m_Settings.TurnFullAngle, angle)
                : 0f;
            if (Slowdown > 0f)
            {
                TurnSide = Vector3.Cross(velocity, ahead).y >= 0f ? 1f : -1f;
            }

            agent.speed = Mathf.Lerp(m_Straight, m_Settings.TurnSpeed, Slowdown);
            agent.acceleration = angle > m_Settings.TurnStartAngle ? m_Settings.TurnGrip : m_Settings.Acceleration;
        }

        public void End(NavMeshAgent agent)
        {
            if (!m_IsActive)
            {
                return;
            }

            m_IsActive = false;
            Slowdown = 0f;

            if (agent == null)
            {
                return;
            }

            agent.acceleration = m_SavedAcceleration;
            agent.angularSpeed = m_SavedAngularSpeed;
        }
    }
}
