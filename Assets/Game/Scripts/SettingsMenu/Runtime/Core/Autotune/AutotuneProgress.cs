namespace Game.Scripts.SettingsMenu.Core
{
    public readonly struct AutotuneProgress
    {
        /// <summary>
        /// Какую часть полосы хода занимает загрузка места замера.
        /// </summary>
        private const float LoadingShare = 0.5f;

        private AutotuneProgress(string title, float value)
        {
            Title = title;
            Value = value;
        }

        /// <summary>
        /// Что меряется сейчас. Null - место замера ещё загружается.
        /// </summary>
        public string Title { get; }

        /// <summary>
        /// Сколько сделано, от 0 до 1. Считается, что не подойдёт ни один набор, кроме последнего.
        /// </summary>
        public float Value { get; }

        /// <param name="loaded">Ход загрузки, от 0 до 1.</param>
        public static AutotuneProgress CreateLoading(float loaded)
        {
            return new AutotuneProgress(null, loaded * LoadingShare);
        }

        /// <param name="measuredCount">Сколько наборов уже измерено.</param>
        public static AutotuneProgress CreateMeasuring(string title, int measuredCount, int candidateCount)
        {
            return new AutotuneProgress(title, LoadingShare + (1f - LoadingShare) * measuredCount / candidateCount);
        }
    }
}
