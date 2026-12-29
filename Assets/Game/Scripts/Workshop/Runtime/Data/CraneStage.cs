namespace Game.Scripts.Workshop.Runtime.Data
{
    /// <summary>
    /// Что сейчас делает кран.
    /// </summary>
    public enum CraneStage
    {
        Idle,

        /// <summary>Мост и тележка едут к плите.</summary>
        Travel,

        /// <summary>Крюк опускается.</summary>
        Lower,

        /// <summary>Мост заводит крюк в петлю плиты.</summary>
        Approach,

        /// <summary>Крюк зацепил плиту.</summary>
        Hitch,

        /// <summary>Плита поднимается.</summary>
        Lift,

        /// <summary>Плита висит.</summary>
        Hold
    }
}
