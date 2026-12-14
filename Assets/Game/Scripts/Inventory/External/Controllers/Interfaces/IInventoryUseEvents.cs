using R3;

namespace Game.Scripts.Inventory.External.Controllers.Interfaces
{
    /// <summary>
    /// Игрок воспользовался инвентарём: предмет добавили, применили (он ушёл из ячейки) или выбрали колёсиком либо цифрой.
    /// Даёт InventoryViewController; на это подписан вид, который делает инвентарь прозрачным (InventoryFadeView).
    /// </summary>
    public interface IInventoryUseEvents
    {
        Observable<Unit> InventoryUsed { get; }
    }
}
