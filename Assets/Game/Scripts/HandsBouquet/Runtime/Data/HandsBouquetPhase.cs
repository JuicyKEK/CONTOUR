namespace Game.Scripts.HandsBouquet
{
    /// <summary>
    /// Что сейчас делает букет из рук.
    /// </summary>
    public enum HandsBouquetPhase
    {
        // Лежит, не взят.
        Lying = 0,
        // В окне осмотра: подбирается к игроку и хватает его.
        Grab = 1,
        // Душит: игрок падает на спину, потом букет отпускает его и соскакивает на пол.
        Strangle = 2,
        // Убегает, игрок встаёт.
        Run = 3,
        // Убежал.
        Gone = 4
    }
}
