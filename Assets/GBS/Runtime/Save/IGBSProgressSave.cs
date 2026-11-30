namespace GBS.Save
{
    /// <summary>
    /// Сохранение прогресса сюжета по вызову: проект подключает его к своей системе сохранений.
    /// </summary>
    public interface IGBSProgressSave
    {
        bool HasSave { get; }

        void SaveProgress();

        void DeleteSave();
    }
}
