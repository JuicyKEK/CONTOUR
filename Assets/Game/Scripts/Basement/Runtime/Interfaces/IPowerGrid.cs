using R3;

namespace Game.Scripts.Basement.Runtime.Interfaces
{
    /// <summary>
    /// Питание подвала: включён ли рубильник в щитовой. От него работает рычаг насоса, а обычный свет
    /// по нему включает сюжет. Даёт SwitchboardController.
    /// </summary>
    public interface IPowerGrid
    {
        ReadOnlyReactiveProperty<bool> IsOn { get; }
    }
}
