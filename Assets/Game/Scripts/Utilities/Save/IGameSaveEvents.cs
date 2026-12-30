using R3;

namespace Game.Scripts.Utilities.Save
{
    /// <summary>
    /// События общего сохранения игры (например, для значка "Игра сохранена"). После каждого
    /// <see cref="IGameSaveService.SaveGame"/> приходит одно из двух.
    /// </summary>
    public interface IGameSaveEvents
    {
        /// <summary>
        /// Игра сохранена: записались все механики.
        /// </summary>
        Observable<Unit> GameSaved { get; }

        /// <summary>
        /// Игра сохранена не полностью: хотя бы одна механика не записалась.
        /// </summary>
        Observable<Unit> GameSaveFailed { get; }
    }
}
