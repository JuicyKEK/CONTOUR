namespace Game.Scripts.Wheelchair
{
    /// <summary>
    /// Что сейчас делают с креслом-каталкой.
    /// </summary>
    public enum WheelchairPhase
    {
        // Стоит само.
        Free = 0,
        // Игрока подтягивает к ручкам.
        Pulling = 1,
        // Берётся за ручки (клип Grab).
        Grabbing = 2,
        // Катит.
        Pushing = 3,
        // Отпускает ручки и отходит (клип Release).
        Releasing = 4
    }
}
