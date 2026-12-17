using R3;

namespace Game.Scripts.Player.Runtime.Interfaces
{
    /// <summary>
    /// На какой предмет смотрит игрок: ключ предмета (ObjectKey) под прицелом взаимодействия - тот же луч и та же
    /// дальность, что у значка E (IPlayerAimState.AimTarget). Даёт PlayerItemGazeController; на это смотрят монстры,
    /// которые проверяют, выбирает ли игрок букет.
    /// </summary>
    public interface IPlayerItemGaze
    {
        // null - прицел не на предмете, который можно взять в инвентарь.
        ReadOnlyReactiveProperty<string> GazedItemKey { get; }
    }
}
