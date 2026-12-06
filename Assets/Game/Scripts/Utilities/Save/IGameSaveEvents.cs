using R3;

namespace Game.Scripts.Utilities.Save
{
    /// <summary>
    /// События общего сохранения игры (например, для значка "Игра сохранена").
    /// </summary>
    public interface IGameSaveEvents
    {
        /// <summary>
        /// Игра сохранена (после <see cref="IGameSaveService.SaveGame"/>).
        /// </summary>
        Observable<Unit> GameSaved { get; }
    }
}
