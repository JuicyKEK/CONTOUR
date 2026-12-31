using UnityEngine;

namespace Game.Scripts.Houses.Zones
{
    /// <summary>
    /// Игрок зашёл сюда - рука колосса бьёт, один раз за загрузку. Точка удара не назначена - бьёт по уступу, где он стоит.
    /// </summary>
    public class ColossusStrikeTrigger : HousesZone
    {
        [Tooltip("Куда бить. Пусто - туда, где игрок.")]
        [SerializeField] private ColossusStrikePoint m_Point;

        public ColossusStrikePoint Point => m_Point;

        /// <summary>Уже сработал.</summary>
        public bool IsFired { get; private set; }

        public void MarkFired()
        {
            IsFired = true;
        }
    }
}
