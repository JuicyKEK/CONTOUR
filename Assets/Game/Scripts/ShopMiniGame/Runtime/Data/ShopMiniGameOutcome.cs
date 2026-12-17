namespace Game.Scripts.ShopMiniGame
{
    /// <summary>
    /// Исход мини-игры. Решается в конце нагнетания (все букеты правильные - победа) или когда вышло время (поражение).
    /// </summary>
    public enum ShopMiniGameOutcome
    {
        None = 0,
        Won = 1,
        Lost = 2
    }
}
