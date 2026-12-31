using Game.Scripts.Houses.Runtime.Data;

namespace Game.Scripts.Houses.Runtime.Interfaces
{
    /// <summary>
    /// Удар по заказу: сюжет, инспектор. Рука занята - ударит, как только освободится. Даёт ColossusWatchController.
    /// </summary>
    public interface IColossusStriker
    {
        void RequestStrike(ColossusTarget target);
    }
}
