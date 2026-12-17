namespace Game.Scripts.NPC.Runtime.Interfaces
{
    /// <summary>
    /// Проверка игрока, которую делает бот, когда видит его (HoleFace: игрок смотрит на букет). Пройдена - бот спокоен,
    /// нет - напрягается. Состояния бота спрашивают её каждый кадр.
    /// </summary>
    public interface INpcPlayerCheck
    {
        bool IsMet { get; }
    }
}
