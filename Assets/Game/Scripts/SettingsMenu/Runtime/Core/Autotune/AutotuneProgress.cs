namespace Game.Scripts.SettingsMenu.Core
{
    public readonly struct AutotuneProgress
    {
        public AutotuneProgress(string title, int step, int stepCount)
        {
            Title = title;
            Step = step;
            StepCount = stepCount;
        }

        /// <summary>
        /// Что меряется сейчас.
        /// </summary>
        public string Title { get; }

        public int Step { get; }

        /// <summary>
        /// Сколько шагов будет, если не подойдёт ни один набор, кроме последнего.
        /// </summary>
        public int StepCount { get; }
    }
}
