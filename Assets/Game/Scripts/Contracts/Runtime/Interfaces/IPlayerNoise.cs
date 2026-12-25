using R3;

namespace Game.Scripts.Contracts
{
    /// <summary>
    /// Шум игрока, который могут услышать монстры. Даёт PlayerNoiseController; неслышные шаги сюда не попадают.
    /// </summary>
    public interface IPlayerNoise
    {
        Observable<PlayerNoise> Made { get; }
    }
}
