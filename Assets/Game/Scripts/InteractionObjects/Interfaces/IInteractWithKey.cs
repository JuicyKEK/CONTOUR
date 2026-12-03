using R3;

namespace Game.Scripts.InteractionObjects.Interfaces
{
    public interface IInteractWithKey
    {
        public Subject<Unit> InteractAction { get; }
    }
}