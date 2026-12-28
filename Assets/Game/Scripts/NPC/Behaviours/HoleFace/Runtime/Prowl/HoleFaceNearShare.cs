using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.HoleFace
{
    /// <summary>
    /// Доля времени неподалёку от игрока: рядом с ним бот копит запас времени на отлучку, вдали - тратит, и в сумме выходит
    /// заданная доля. Накопил - может уйти, истратил - пора назад.
    /// </summary>
    public sealed class HoleFaceNearShare
    {
        // Больше запаса (с) не копится - иначе после долгого времени рядом бот надолго пропал бы. И долг не больше: после
        // долгого поиска вдали бот не ходил бы за игроком по пятам несколько минут.
        private const float MaxReserve = 8f;
        // С таким запасом бот уходит, с таким - возвращается: дорога назад тоже идёт в отлучку.
        private const float LeaveReserve = 4f;
        private const float ReturnReserve = 2f;

        private readonly float m_Share;
        private float m_Reserve;

        public HoleFaceNearShare(float share)
        {
            m_Share = share;
        }

        /// <summary>Сейчас бот может быть вдали от игрока.</summary>
        public bool CanBeAway { get; private set; }

        public void Tick(bool isNear, float deltaTime)
        {
            float change = isNear ? 1f - m_Share : -m_Share;
            m_Reserve = Mathf.Clamp(m_Reserve + change * deltaTime, -MaxReserve, MaxReserve);

            if (m_Reserve >= LeaveReserve)
            {
                CanBeAway = true;
            }
            else if (m_Reserve <= ReturnReserve)
            {
                CanBeAway = false;
            }
        }

        public void Reset()
        {
            m_Reserve = 0f;
            CanBeAway = false;
        }
    }
}
