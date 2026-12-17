using Game.Scripts.Inventory;
using R3;

namespace Game.Scripts.Player.Runtime.Interfaces
{
    /// <summary>
    /// Наведён ли прицел игрока на объект, с которым можно взаимодействовать (тот же момент, когда виден значок
    /// взаимодействия). Даёт PlayerInteractiveController; на это подписан вид инвентаря (InventoryFadeView).
    /// </summary>
    public interface IPlayerAimState
    {
        ReadOnlyReactiveProperty<bool> IsAimingAtInteractable { get; }

        // На что именно наведён прицел; null - ни на что.
        ReadOnlyReactiveProperty<IInteraction> AimTarget { get; }
    }
}
