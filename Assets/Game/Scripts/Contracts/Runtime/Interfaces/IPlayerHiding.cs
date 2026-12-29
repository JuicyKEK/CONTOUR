using R3;

namespace Game.Scripts.Contracts
{
    /// <summary>
    /// Игрок спрятался (сидит в шкафу): монстры его не видят и не слышат, взгляд на лицо монстра не копится, мимики его не
    /// замечают. Даёт PlayerHidingController (на игроке). Брать необязательной зависимостью -
    /// [Inject(IsOptional = true)]: в сцене без укрытий его нет, это значит «не спрятан».
    /// </summary>
    public interface IPlayerHiding
    {
        ReadOnlyReactiveProperty<bool> IsHidden { get; }
    }
}
