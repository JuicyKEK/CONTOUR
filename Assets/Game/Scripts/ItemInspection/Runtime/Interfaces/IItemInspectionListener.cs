namespace Game.Scripts.ItemInspection
{
    /// <summary>
    /// Компонент на осматриваемом объекте (или на его дочернем), который узнаёт, что предмет взяли в окно осмотра и что
    /// окно закрывается (например, ItemInspectionSoundView - звук предмета).
    /// </summary>
    public interface IItemInspectionListener
    {
        /// <summary>
        /// Предмет взяли в окно осмотра: он полетел к камере.
        /// </summary>
        void OnInspectionStarted();

        /// <summary>
        /// Окно закрывается: предмет взяли, от него отказались или осмотр прервали.
        /// </summary>
        void OnInspectionClosing();
    }
}
