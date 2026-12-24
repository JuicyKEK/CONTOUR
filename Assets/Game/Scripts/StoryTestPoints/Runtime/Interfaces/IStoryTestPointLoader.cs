namespace Game.Scripts.StoryTestPoints.Core
{
    /// <summary>
    /// Загружает игру с тестовой точки.
    /// </summary>
    public interface IStoryTestPointLoader
    {
        // false - загрузка не началась (причина в консоли).
        bool Load(StoryTestPoint point);
    }
}
