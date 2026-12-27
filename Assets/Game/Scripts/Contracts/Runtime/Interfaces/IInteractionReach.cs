namespace Game.Scripts.Contracts
{
    /// <summary>
    /// Объект со своей дальностью взаимодействия: крупный, его замечают и берут издалека (кресло-каталка). Висит там же, где
    /// IInteraction. Остальные объекты берутся с общей дальности PlayerInteractiveController.
    /// </summary>
    public interface IInteractionReach
    {
        /// <summary>
        /// С какого расстояния от глаз до коллайдера объекта с ним можно взаимодействовать, м.
        /// </summary>
        float Reach { get; }
    }
}
