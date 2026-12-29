namespace Game.Scripts.Workshop.Runtime.Data
{
    /// <summary>
    /// Что сейчас с железной дверью лаборатории (LabDoorController).
    /// </summary>
    public enum LabDoorStage
    {
        /// <summary>Закрыта.</summary>
        Closed,

        /// <summary>Код принят, пауза перед колесом.</summary>
        Waiting,

        /// <summary>Крутится колесо, отходят засовы.</summary>
        Unlocking,

        /// <summary>Створка открывается.</summary>
        Opening,

        /// <summary>Открыта.</summary>
        Open
    }
}
