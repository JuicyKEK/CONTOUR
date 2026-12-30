namespace Game.Scripts.ItemInspection
{
    /// <summary>
    /// Компонент на том же объекте, который осматривают, для предмета с нарисованным на нём текстом (ItemInspectionText).
    /// На русском языке ничего не меняет, на других под предметом появляется перевод этого текста.
    /// </summary>
    public interface IItemInspectionTextSource
    {
        /// <summary>
        /// Русский текст, как он нарисован на предмете.
        /// </summary>
        string Text { get; }
    }
}
