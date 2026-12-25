namespace Game.Scripts.LocationScene.Runtime.Controllers
{
    /// <summary>
    /// Запрошен ли на этот запуск игры обход для записи прогрева шейдеров: с ним главное меню запускает игру само.
    /// Признак ставит и сбрасывает обход (ShaderWarmupTourController) - при каждом запуске, до загрузки первой сцены.
    /// </summary>
    public static class ShaderWarmupTourRequest
    {
        private static bool s_IsRequested;

        /// <summary>
        /// Обход запрошен: аргумент -warmupTour или меню редактора.
        /// </summary>
        public static bool IsRequested => s_IsRequested;

        public static void SetRequested(bool isRequested)
        {
            s_IsRequested = isRequested;
        }
    }
}
