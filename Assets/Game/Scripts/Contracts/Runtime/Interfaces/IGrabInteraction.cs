using R3;

namespace Game.Scripts.Contracts
{
    /// <summary>
    /// Объект, который берут по E и ведут, пока не нажмут E снова (кресло-каталка). Висит на том же объекте, что и
    /// IInteraction: нажатие E проходит как обычно (Interact и слушатели), и если объект после него взялся (IsGrabbed),
    /// PlayerInteractiveController запоминает его: луч не пускается, следующее E - Release. Объект может отпустить и
    /// сам (IsGrabbed = false) - тогда всё снова как обычно.
    /// </summary>
    public interface IGrabInteraction
    {
        ReadOnlyReactiveProperty<bool> IsGrabbed { get; }

        void Release();
    }
}
