namespace Game.Scripts.Player.Runtime.Interfaces
{
    /// <summary>
    /// Взгляд игрока, которым управляет объект (кресло-каталка): куда наклонён, насколько можно наклонить и поворот тела
    /// вслед за объектом. Влево-вправо взгляд ограничивает <see cref="IPlayerYawLimit"/>. Наклон в градусах: больше нуля -
    /// вниз.
    /// </summary>
    public interface IPlayerLookControl
    {
        void SetPitch(float pitch);

        /// <summary>
        /// Наклонить взгляд можно не дальше up градусов вверх и down вниз от горизонта.
        /// </summary>
        void SetPitchLimit(float up, float down);

        void ClearPitchLimit();

        /// <summary>
        /// Повернуть тело на yaw градусов (больше нуля - вправо) вместе с серединой IPlayerYawLimit: игрок продолжает смотреть
        /// туда же относительно объекта, который его поворачивает.
        /// </summary>
        void TurnBody(float yaw);
    }
}
