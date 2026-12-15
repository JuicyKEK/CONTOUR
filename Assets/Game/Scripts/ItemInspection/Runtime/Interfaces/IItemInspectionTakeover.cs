namespace Game.Scripts.ItemInspection
{
    /// <summary>
    /// Предмет, который сам ведёт окно осмотра: открывается оно как обычно, но кнопки, Esc, вращение и приближение не
    /// работают, копию предмета двигает он, и он же решает, когда окно закрыть. Подбора и отказа нет: что будет с
    /// предметом дальше - его дело. Лежит на том же объекте, что и InspectOnFirstPickup (пример - HandsBouquetController).
    /// </summary>
    public interface IItemInspectionTakeover
    {
        /// <summary>
        /// Окно открывается, предмет ещё не полетел к камере. true - дальше окно ведёт предмет, false - обычный осмотр.
        /// </summary>
        bool TryTakeOver(IItemInspectionStage stage);

        /// <summary>
        /// Каждый кадр, когда предмет уже перед камерой, а поза его анимации на этот кадр готова. false - окно больше не
        /// нужно: оно закрывается сразу, без полёта предмета.
        /// </summary>
        bool UpdateTakeover();

        /// <summary>
        /// Окно закрыто: пауза снята, управление у игрока, сам предмет снова виден. isCompleted - закрыл предмет
        /// (UpdateTakeover вернул false), иначе осмотр прервали (например, выгрузили сцену).
        /// </summary>
        void OnTakeoverEnded(bool isCompleted);
    }
}
