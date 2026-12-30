namespace Game.Scripts.Lab.Runtime.Data
{
    /// <summary>
    /// Где лебёдка (WinchController) в своём ходе: на стопоре, не заведена, её заводят, заведена, зажим летит, держит, цепь
    /// сматывается.
    /// </summary>
    public enum WinchStage
    {
        /// <summary>На стопоре: ни рукоять, ни рычаг не работают.</summary>
        Locked = 0,

        /// <summary>Не заведена: можно заводить рукоятью.</summary>
        Slack = 1,

        /// <summary>Рукоять крутят: шумит.</summary>
        Winding = 2,

        /// <summary>Заведена: можно дёрнуть рычаг.</summary>
        Ready = 3,

        /// <summary>Рычаг дёрнули: зажим летит.</summary>
        Firing = 4,

        /// <summary>Зажим держит оковы.</summary>
        Holding = 5,

        /// <summary>Промах или цель вырвалась: цепь сматывается (шумит), потом снова «не заведена».</summary>
        Reeling = 6
    }
}
