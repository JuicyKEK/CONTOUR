namespace Game.Scripts.ItemInspection
{
    /// <summary>
    /// Компонент на том же объекте, что и InspectOnFirstPickup, который говорит, насколько крупно показать этот предмет в
    /// окне осмотра (ItemInspectionSize). Нет такого компонента - размер и место общие для всех предметов (Screen Size и
    /// Screen Offset Y у ItemInspectionController).
    /// </summary>
    public interface IItemInspectionSizeSource
    {
        /// <summary>
        /// Какую часть высоты экрана занимает предмет (по описанной вокруг него сфере). 0 - общий размер.
        /// </summary>
        float ScreenSize { get; }

        /// <summary>
        /// На сколько предмет стоит выше остальных, доля высоты экрана. 0 - там же, где все.
        /// </summary>
        float ScreenOffsetY { get; }
    }
}
