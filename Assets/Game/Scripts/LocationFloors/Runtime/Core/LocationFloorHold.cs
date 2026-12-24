namespace Game.Scripts.LocationFloors.Runtime.Core
{
    /// <summary>
    /// Что держать включённым с задержкой выключения: нужное включено сразу, ненужное выключается, только когда не нужно уже
    /// столько секунд. Индекс - этаж. Одинаково для самих этажей и для Kept Objects этажей.
    /// </summary>
    public sealed class LocationFloorHold
    {
        private readonly bool[] m_IsOn;
        private readonly float[] m_LastWantedTime;

        public LocationFloorHold(int floorCount)
        {
            m_IsOn = new bool[floorCount];
            m_LastWantedTime = new float[floorCount];
        }

        public bool IsOn(int floor)
        {
            return m_IsOn[floor];
        }

        /// <summary>
        /// Как этаж стоит в сцене до первого <see cref="Update"/>.
        /// </summary>
        public void SetInitial(int floor, bool isOn)
        {
            m_IsOn[floor] = isOn;
        }

        /// <summary>
        /// true - этаж теперь надо включить или выключить. now - секунды реального времени.
        /// </summary>
        public bool Update(int floor, bool isWanted, float now, float turnOffDelaySeconds)
        {
            if (isWanted)
            {
                m_LastWantedTime[floor] = now;
            }

            bool isOn = isWanted || m_IsOn[floor] && now - m_LastWantedTime[floor] < turnOffDelaySeconds;

            if (isOn == m_IsOn[floor])
            {
                return false;
            }

            m_IsOn[floor] = isOn;
            return true;
        }
    }
}
