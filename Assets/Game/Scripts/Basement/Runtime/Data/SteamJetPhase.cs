namespace Game.Scripts.Basement.Runtime.Data
{
    /// <summary>
    /// Что сейчас со струёй. Убивает только <see cref="On"/>.
    /// </summary>
    public enum SteamJetPhase
    {
        /// <summary>Струи нет.</summary>
        Off = 0,

        /// <summary>Труба дрожит и свистит: сейчас ударит, ещё можно отойти.</summary>
        Warning = 1,

        /// <summary>Бьёт в полную силу.</summary>
        On = 2,

        /// <summary>Гаснет.</summary>
        Fading = 3
    }

    /// <summary>
    /// Когда струя бьёт: до переключения насоса или после него.
    /// </summary>
    public enum SteamJetTime
    {
        BeforeSwitch = 0,
        AfterSwitch = 1
    }

    /// <summary>
    /// Чем бьёт струя.
    /// </summary>
    public enum SteamJetKind
    {
        Steam = 0,
        BoilingWater = 1
    }
}
