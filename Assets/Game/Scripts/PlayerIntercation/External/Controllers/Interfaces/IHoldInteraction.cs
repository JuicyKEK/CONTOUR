using R3;

namespace Game.Scripts.InputController
{
    /// <summary>
    /// Объект, с которым взаимодействуют удержанием E (толкнуть тяжёлый стеллаж, открутить вентиль). Висит на том же
    /// объекте, что и IInteraction: нажатие E проходит как обычно (Interact и слушатели), а дальше, пока E держат и
    /// объект перед игроком, PlayerInteractiveController каждый кадр вызывает HoldTick. Отпустили E, отвернулись,
    /// отошли, отобрали управление или действие выполнено (HoldProgress дошёл до 1) - HoldEnd.
    /// </summary>
    public interface IHoldInteraction
    {
        /// <summary>Сколько сделано, 0..1 (1 - действие выполнено).</summary>
        ReadOnlyReactiveProperty<float> HoldProgress { get; }

        void HoldTick(float deltaTime);
        void HoldEnd();
    }
}
