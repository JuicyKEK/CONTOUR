using R3;

namespace Game.Scripts.Houses.Runtime.Interfaces
{
    /// <summary>
    /// Прыжок игрока в подвешенных домах. Даёт HousesJumpController.
    /// </summary>
    public interface IHousesJump
    {
        /// <summary>Игрок оттолкнулся.</summary>
        Observable<Unit> Jumped { get; }
    }
}
