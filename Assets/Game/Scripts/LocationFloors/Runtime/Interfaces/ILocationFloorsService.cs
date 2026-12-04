namespace Game.Scripts.LocationFloors.Runtime.Interfaces
{
    /// <summary>
    /// Этажи локации, которые включаются по мере движения игрока (LocationFloorsController).
    /// </summary>
    public interface ILocationFloorsService
    {
        /// <summary>
        /// Переключение закончено: этажи, нужные там, где сейчас игрок, включены целиком, лишние выключены.
        /// Что игрок переместился, контроллер замечает в своём следующем CustomUpdate.
        /// </summary>
        bool IsSettled { get; }

        /// <summary>
        /// Нужны все этажи: переключение этажей выключено (Switch Floors) или запрошены все этажи (SetAllFloorsActive).
        /// </summary>
        bool IsAllFloors { get; }

        /// <summary>
        /// true - держать включёнными все этажи (например, обход для прогрева шейдеров ищет точки обзора на всех
        /// этажах сразу); false - снова только этажи рядом с игроком.
        /// </summary>
        void SetAllFloorsActive(bool isAllActive);
    }
}
