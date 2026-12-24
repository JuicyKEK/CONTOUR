using UnityEngine;

namespace Game.Scripts.HandsBouquet.Core
{
    /// <summary>
    /// Побег букета по полу: куда он бежит, обходя препятствия, где он сейчас и не пора ли ему исчезнуть. Модель по этому
    /// пути ведёт HandsBouquetMotionView.
    /// </summary>
    public class HandsBouquetRun
    {
        // За сколько секунд букет набирает скорость.
        private const float StartDuration = 0.25f;
        // Как быстро он поднимается и опускается вслед за полом, м/с.
        private const float FloorSpeed = 3f;
        private const float StopDistance = 0.15f;

        private readonly HandsBouquetSurroundings m_Surroundings;
        private readonly HandsBouquetRunSettings m_Settings;
        private float m_Time;
        private float m_TargetHeading;

        /// <summary>
        /// Точка пола под букетом.
        /// </summary>
        public Vector3 Position { get; private set; }

        /// <summary>
        /// Куда он бежит: поворот вокруг вертикали, градусы.
        /// </summary>
        public float Heading { get; private set; }

        /// <summary>
        /// Секунды клипа бега, без повторов: пока букет разгоняется, идут медленнее.
        /// </summary>
        public float ClipTime { get; private set; }

        public HandsBouquetRun(HandsBouquetSurroundings surroundings, HandsBouquetRunSettings settings, Vector3 position, float heading)
        {
            m_Surroundings = surroundings;
            m_Settings = settings;
            Position = position;
            Heading = heading;
            m_TargetHeading = m_Surroundings.FindHeading(position, heading, m_Settings.LookAhead * 3f);
        }

        public void Step(float deltaTime)
        {
            m_Time += deltaTime;
            float start = Mathf.Clamp01(m_Time / StartDuration);
            ClipTime += deltaTime * start;

            var position = Position;

            if (m_Surroundings.GetFreeDistance(position, m_TargetHeading, m_Settings.LookAhead) < m_Settings.LookAhead)
            {
                m_TargetHeading = m_Surroundings.FindHeading(position, m_TargetHeading, m_Settings.LookAhead * 2f);
            }

            Heading = Mathf.MoveTowardsAngle(Heading, m_TargetHeading, m_Settings.TurnSpeed * deltaTime);
            float step = m_Settings.Speed * start * deltaTime;

            if (m_Surroundings.GetFreeDistance(position, Heading, step + StopDistance) >= step + StopDistance)
            {
                position += Quaternion.AngleAxis(Heading, Vector3.up) * Vector3.forward * step;
            }

            if (m_Surroundings.TryFindFloor(position + Vector3.up * 0.5f, 1f, out float floor))
            {
                position.y = Mathf.MoveTowards(position.y, floor, FloorSpeed * deltaTime);
            }

            Position = position;
        }

        /// <summary>
        /// Букет убежал: пробежал сколько нужно, и игрок его не видит - или вышло время. bounds - габариты букета сейчас.
        /// </summary>
        public bool IsFinished(Camera playerCamera, Bounds bounds)
        {
            if (m_Time < m_Settings.MinDuration)
            {
                return false;
            }

            return m_Time >= m_Settings.MaxDuration || playerCamera == null || !m_Surroundings.IsSeen(playerCamera, bounds);
        }
    }
}
