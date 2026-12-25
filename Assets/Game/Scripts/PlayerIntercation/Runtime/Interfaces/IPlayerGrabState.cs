using R3;

namespace Game.Scripts.Player.Runtime.Interfaces
{
    /// <summary>
    /// Держит ли игрок объект, который взял по E и ведёт (IGrabInteraction). Даёт PlayerInteractiveController; на это
    /// подписан вид точки прицела (PlayerReticleView).
    /// </summary>
    public interface IPlayerGrabState
    {
        ReadOnlyReactiveProperty<bool> IsGrabbing { get; }
    }
}
