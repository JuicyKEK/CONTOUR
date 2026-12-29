namespace Game.Scripts.NPC.Behaviours.Flesh
{
    /// <summary>
    /// Когда звучит занос Flesh_3. Занос начался - сброс скорости на повороте (FleshHeavyTurns.Slowdown) дошёл до Skid Sound
    /// Start: звук один раз. Следующий - только когда занос кончился (сброс ниже Skid Sound Reset, он меньше Start - на
    /// границе звук не строчит) и от прошлого звука прошло не меньше Skid Sound Pause; начался раньше - без звука. Пока игрок
    /// схвачен и в убийстве - молчит; занос, шедший в это время, считается начатым.
    /// </summary>
    public sealed class FleshSkidSound
    {
        private readonly FleshHuntSettingsSO m_Settings;
        private bool m_IsSkidding;
        private float m_LastTime = float.NegativeInfinity;

        public FleshSkidSound(FleshHuntSettingsSO settings)
        {
            m_Settings = settings;
        }

        /// <summary>Сколько раз звучал занос (для отладки и проверок).</summary>
        public int Count { get; private set; }

        /// <summary>
        /// Раз в кадр. Возвращает true, если звук заноса надо сыграть сейчас.
        /// </summary>
        /// <param name="slowdown">Сброс скорости на повороте: 0 - прямая, 1 - крутой поворот (FleshHeavyTurns.Slowdown).</param>
        /// <param name="isMuted">Игрок схвачен или идёт убийство.</param>
        /// <param name="time">Время игры, с.</param>
        public bool Tick(float slowdown, bool isMuted, float time)
        {
            if (isMuted)
            {
                m_IsSkidding = slowdown >= m_Settings.SkidSoundReset;
                return false;
            }

            if (m_IsSkidding)
            {
                m_IsSkidding = slowdown >= m_Settings.SkidSoundReset;
                return false;
            }

            if (slowdown < m_Settings.SkidSoundStart || slowdown <= 0f)
            {
                return false;
            }

            m_IsSkidding = true;

            if (time - m_LastTime < m_Settings.SkidSoundPause)
            {
                return false;
            }

            m_LastTime = time;
            Count++;
            return true;
        }
    }
}
