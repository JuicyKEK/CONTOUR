using Game.Scripts.Music.Data;

namespace Game.Scripts.Music.Core
{
    /// <summary>
    /// Какой уровень музыки даёт один монстр. Помнит, что было до его нынешнего состояния: бег к месту, где он потерял игрока, -
    /// ещё погоня, а такой же бег на шум - уже нет.
    /// </summary>
    public sealed class MusicThreatMemory
    {
        private MusicLevel m_Level;
        private float m_AwaySeconds;

        public void Reset()
        {
            m_Level = MusicLevel.Calm;
            m_AwaySeconds = 0f;
        }

        /// <param name="isHarmful">Монстр сейчас может навредить игроку.</param>
        /// <param name="distance">До игрока по полу, м.</param>
        /// <param name="height">До игрока по высоте, м.</param>
        public MusicLevel Read(in MusicStateLevel state, bool isHarmful, float distance, float height, in MusicThreatDistances distances,
            float deltaTime)
        {
            var kept = m_Level < state.KeepsUpTo ? m_Level : state.KeepsUpTo;
            var level = kept > state.Level ? kept : state.Level;

            if (level == MusicLevel.Chase && m_Level != MusicLevel.Chase)
            {
                m_AwaySeconds = 0f;
            }

            m_Level = level;

            if (m_Level >= MusicLevel.Search)
            {
                return IsHuntNear(distance, height, distances, deltaTime) ? m_Level : MusicLevel.Calm;
            }

            m_AwaySeconds = 0f;
            bool isNear = isHarmful && distance <= distances.Near && height <= distances.NearHeight;
            return m_Level == MusicLevel.Near && isNear ? MusicLevel.Near : MusicLevel.Calm;
        }

        // Погоне издалека (по лестнице) даётся время догнать, поиск вдалеке не считается сразу.
        private bool IsHuntNear(float distance, float height, in MusicThreatDistances distances, float deltaTime)
        {
            if (distance <= distances.Hunt && height <= distances.HuntHeight)
            {
                m_AwaySeconds = 0f;
                return true;
            }

            m_AwaySeconds += deltaTime;
            return m_Level == MusicLevel.Chase && m_AwaySeconds < distances.AwaySeconds;
        }
    }
}
