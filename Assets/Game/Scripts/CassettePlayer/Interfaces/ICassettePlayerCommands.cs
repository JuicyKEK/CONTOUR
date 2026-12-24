namespace Game.Scripts.Instructions.Interfaces
{
    /// <summary>
    /// Команды кассетного плеера - кнопки и полоса прогресса его панели. Даёт CassettePlayerController.
    /// </summary>
    public interface ICassettePlayerCommands
    {
        /// <summary>
        /// Запустить найденную кассету с начала.
        /// </summary>
        void PlayTape(string tapeId);

        void Pause();

        /// <summary>
        /// Кнопка Play: кассета на паузе - продолжает с того же места; доиграла - запускает с начала.
        /// </summary>
        void Resume();

        /// <summary>
        /// Перемотать: progress - доля от длины кассеты, 0..1.
        /// </summary>
        void Seek(float progress);

        void SkipBack();

        void SkipForward();
    }
}
