namespace Game.Scripts.Wheelchair
{
    /// <summary>
    /// Что сейчас с монстром: настроение, пока кресло стоит само, или то, что с ним делает игрок. По нему виды выбирают
    /// анимацию и голос.
    /// </summary>
    public enum WheelchairMonsterState
    {
        Calm = 0,
        Irritated = 1,
        Screaming = 2,
        Grabbed = 3,
        Pushed = 4,
        Released = 5,
        // Игрок подходит к ручкам.
        Approached = 6
    }
}
