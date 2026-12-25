namespace Game.Scripts.Contracts
{
    /// <summary>
    /// Готов ли бот к началу игры: включённых ботов экран загрузки ждёт (LocationGameStarter). Даёт NpcController.
    /// </summary>
    public interface INpcStartReadiness
    {
        /// <summary>Бот запущен (прошёл MethodStart).</summary>
        bool IsInitialized { get; }

        /// <summary>
        /// Бот запущен, и его агент, если включён, стоит на NavMesh (выключенный агент - бот стоит в позе, его не ждём).
        /// </summary>
        bool IsReadyToStart { get; }
    }
}
