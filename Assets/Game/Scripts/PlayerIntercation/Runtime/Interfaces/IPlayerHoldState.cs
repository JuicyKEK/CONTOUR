using R3;

namespace Game.Scripts.Player.Runtime.Interfaces
{
    /// <summary>
    /// Удержание E игроком: смотрит ли он на объект с удержанием, держит ли E и сколько сделано. Даёт
    /// PlayerInteractiveController; на это подписаны виды игрока (кольцо вокруг прицела).
    /// </summary>
    public interface IPlayerHoldState
    {
        /// <summary>Прицел на объекте с удержанием, которое ещё не выполнено (держат E или нет).</summary>
        ReadOnlyReactiveProperty<bool> IsAimingAtHold { get; }

        ReadOnlyReactiveProperty<bool> IsHolding { get; }

        /// <summary>Сколько сделано, 0..1.</summary>
        ReadOnlyReactiveProperty<float> HoldProgress { get; }
    }
}
