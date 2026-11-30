namespace Game.Scripts.Player.Runtime.Interfaces
{
    /// <summary>
    /// Ограничение поворота игрока влево-вправо: от направления, куда он смотрел в момент SetYawLimit, - не дальше
    /// left градусов влево и right вправо (например, пока держат E на объекте с удержанием). Наклон вверх-вниз не
    /// ограничивается. ClearYawLimit - снова вертится свободно.
    /// </summary>
    public interface IPlayerYawLimit
    {
        void SetYawLimit(float left, float right);
        void ClearYawLimit();
    }
}
