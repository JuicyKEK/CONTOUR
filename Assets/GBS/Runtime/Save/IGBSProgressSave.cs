namespace GBS.Save
{
    /// <summary>
    /// Сохранение прогресса сюжета по вызову: проект подключает его к своей системе сохранений.
    /// </summary>
    public interface IGBSProgressSave
    {
        bool HasSave { get; }

        /// <summary>
        /// Записывает прогресс сюжета. false - не записано (причина в логе).
        /// </summary>
        bool SaveProgress();

        void DeleteSave();
    }
}
