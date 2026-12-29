namespace Game.Scripts.NPC.Behaviours.Shadow
{
    /// <summary>
    /// Доля времени неподалёку от игрока - тем же счётом, что HoleFaceNearShare, но запас на отлучку свой, из настроек Тени:
    /// рядом с игроком копится запас времени, вдали тратится, в сумме выходит заданная доля. Накопил - может уйти, истратил -
    /// пора назад. Чем больше разница «ушёл - вернулся», тем длиннее и отлучка, и время рядом.
    /// </summary>
    public sealed class ShadowNearShare
    {
        private readonly ShadowSettingsSO m_Settings;
        private float m_Reserve;

        public ShadowNearShare(ShadowSettingsSO settings)
        {
            m_Settings = settings;
        }

        /// <summary>Сейчас бот может быть вдали от игрока.</summary>
        public bool CanBeAway { get; private set; }

        public void Tick(bool isNear, float deltaTime)
        {
            float share = m_Settings.NearShare;
            float max = m_Settings.ReserveMax;
            float change = isNear ? 1f - share : -share;
            m_Reserve = UnityEngine.Mathf.Clamp(m_Reserve + change * deltaTime, -max, max);

            if (m_Reserve >= m_Settings.ReserveLeave)
            {
                CanBeAway = true;
            }
            else if (m_Reserve <= m_Settings.ReserveReturn)
            {
                CanBeAway = false;
            }
        }
    }
}
