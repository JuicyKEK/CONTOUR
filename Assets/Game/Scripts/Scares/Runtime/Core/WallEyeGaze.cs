using UnityEngine;

namespace Game.Scripts.Scares
{
    /// <summary>
    /// Куда смотрит глаз на стене (WallEyeView): градусы от положения покоя, x - вбок, y - вверх, не дальше Max Angles.
    /// За игроком - как живой глаз: стоит на месте, а когда игрок ушёл дальше Jump Angle, коротким рывком догоняет.
    /// Игрока не видно - медленно переходит между случайными точками. Мелкое дрожание - всегда.
    /// </summary>
    public sealed class WallEyeGaze
    {
        // Чем дальше рывок, тем он дольше: 2 градуса - около 0,04 с, 40 градусов - 0,15 с.
        private const float JumpSeconds = 0.03f;
        private const float JumpSecondsPerDegree = 0.003f;
        private const float MinJumpPause = 0.1f;
        private const float MaxJumpPause = 0.25f;
        private const float TremorFrequency = 8f;

        private readonly Vector2 m_MaxAngles;
        private readonly float m_JumpAngle;
        private readonly float m_TremorAngle;
        private readonly float m_WanderSpeed;
        private readonly Vector2 m_WanderPause;

        private Vector2 m_From;
        private Vector2 m_To;
        private float m_MoveTime;
        private float m_MoveSeconds;
        private float m_Pause;
        private float m_TremorTime;
        private bool m_IsWandering = true;

        public WallEyeGaze(Vector2 maxAngles, float jumpAngle, float tremorAngle, float wanderSpeed, Vector2 wanderPause)
        {
            m_MaxAngles = maxAngles;
            m_JumpAngle = jumpAngle;
            m_TremorAngle = tremorAngle;
            m_WanderSpeed = wanderSpeed;
            m_WanderPause = wanderPause;
        }

        /// <summary>Поворот глаза от положения покоя (+Z - взгляд, +Y - вверх).</summary>
        public Quaternion Rotation
        {
            get
            {
                var angles = Current + Tremor;
                return Quaternion.Euler(-angles.y, angles.x, 0f);
            }
        }

        private bool IsMoving => m_MoveTime < m_MoveSeconds;

        private Vector2 Current => IsMoving
            ? Vector2.Lerp(m_From, m_To, Mathf.SmoothStep(0f, 1f, m_MoveTime / m_MoveSeconds))
            : m_To;

        private Vector2 Tremor => new Vector2(
            Mathf.PerlinNoise(m_TremorTime, 0.3f) - 0.5f,
            Mathf.PerlinNoise(0.7f, m_TremorTime) - 0.5f) * (2f * m_TremorAngle);

        /// <param name="direction">Направление на игрока в осях покоя глаза.</param>
        public void Follow(Vector3 direction, float deltaTime)
        {
            Advance(deltaTime);

            var target = ToAngles(direction);
            bool isReady = !IsMoving && m_Pause <= 0f && Vector2.Distance(m_To, target) > m_JumpAngle;

            // Только что заметил игрока - рывок сразу, не досматривая прежнюю точку.
            if (m_IsWandering || isReady)
            {
                m_IsWandering = false;
                MoveTo(target, JumpSeconds + JumpSecondsPerDegree * Vector2.Distance(Current, target));
                m_Pause = Random.Range(MinJumpPause, MaxJumpPause);
            }
        }

        public void Wander(float deltaTime)
        {
            Advance(deltaTime);

            // Только что потерял игрока - сначала ещё смотрит туда, где видел его в последний раз.
            if (!m_IsWandering)
            {
                m_IsWandering = true;
                m_Pause = Random.Range(m_WanderPause.x, m_WanderPause.y);
                return;
            }

            if (IsMoving || m_Pause > 0f)
            {
                return;
            }

            var target = new Vector2(
                Random.Range(-m_MaxAngles.x, m_MaxAngles.x),
                Random.Range(-m_MaxAngles.y, m_MaxAngles.y));

            MoveTo(target, Vector2.Distance(m_To, target) / m_WanderSpeed);
            m_Pause = Random.Range(m_WanderPause.x, m_WanderPause.y);
        }

        private void Advance(float deltaTime)
        {
            m_TremorTime += deltaTime * TremorFrequency;

            if (IsMoving)
            {
                m_MoveTime += deltaTime;
            }
            else
            {
                m_Pause -= deltaTime;
            }
        }

        private void MoveTo(Vector2 target, float seconds)
        {
            m_From = Current;
            m_To = target;
            m_MoveTime = 0f;
            m_MoveSeconds = seconds;
        }

        private Vector2 ToAngles(Vector3 direction)
        {
            float flat = new Vector2(direction.x, direction.z).magnitude;
            float side = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
            float up = Mathf.Atan2(direction.y, flat) * Mathf.Rad2Deg;

            return new Vector2(
                Mathf.Clamp(side, -m_MaxAngles.x, m_MaxAngles.x),
                Mathf.Clamp(up, -m_MaxAngles.y, m_MaxAngles.y));
        }
    }
}
