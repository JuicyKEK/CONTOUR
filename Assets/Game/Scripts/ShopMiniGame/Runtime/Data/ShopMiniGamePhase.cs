namespace Game.Scripts.ShopMiniGame
{
    /// <summary>
    /// Стадия мини-игры в магазине: Waiting -> Running -> (положены все букеты) Suspense -> Blackout -> Won или Lost;
    /// время вышло - сразу Blackout -> Lost.
    /// </summary>
    public enum ShopMiniGamePhase
    {
        /// <summary>Игрок ещё не коснулся триггера старта.</summary>
        Waiting = 0,

        /// <summary>Время идёт, букеты кладут на стол.</summary>
        Running = 1,

        /// <summary>Положен последний букет: время стоит, игра нагнетает.</summary>
        Suspense = 2,

        /// <summary>Исход уже решён (ShopMiniGameOutcome), гаснет свет: режиссёр монстров разыгрывает победу или поражение.</summary>
        Blackout = 3,

        Won = 4,

        Lost = 5
    }
}
