namespace Game.Scripts.Workshop.Runtime.Data
{
    /// <summary>
    /// Что сейчас с дверью, которая ждёт загрузки соседней локации (LoadingDoor).
    /// </summary>
    public enum LoadingDoorStatus
    {
        /// <summary>Сюжет ещё не разрешил: нужен пропуск или дверь открывают с другой стороны.</summary>
        Locked,

        /// <summary>Разрешено, но локация за дверью не загружена и сейчас не нужна: игрок далеко.</summary>
        Closed,

        /// <summary>Разрешено, локация за дверью грузится: игрок рядом и ждёт.</summary>
        Loading,

        /// <summary>Всё загружено, дверь отперта.</summary>
        Ready
    }
}
