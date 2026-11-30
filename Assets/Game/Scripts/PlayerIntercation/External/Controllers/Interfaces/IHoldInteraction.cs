using R3;

namespace Game.Scripts.InputController
{
    /// <summary>
    /// Объект, с которым взаимодействуют удержанием E (толкнуть тяжёлый стеллаж, открутить вентиль). Висит на том же
    /// объекте, что и IInteraction: нажатие E проходит как обычно (Interact и слушатели), а дальше, пока E держат и
    /// игрок рядом, PlayerInteractiveController каждый кадр вызывает HoldTick - даже если объект ушёл из прицела.
    /// Головой при этом можно вертеть не дальше LookLimitLeft / LookLimitRight градусов от направления в начале.
    /// Отпустили E, отошли, отобрали управление или действие выполнено (HoldProgress дошёл до 1) - HoldEnd.
    /// </summary>
    public interface IHoldInteraction
    {
        /// <summary>Сколько сделано, 0..1 (1 - действие выполнено).</summary>
        ReadOnlyReactiveProperty<float> HoldProgress { get; }

        /// <summary>На сколько градусов игрок может повернуться влево, пока держит E.</summary>
        float LookLimitLeft { get; }

        /// <summary>На сколько градусов игрок может повернуться вправо, пока держит E.</summary>
        float LookLimitRight { get; }

        void HoldTick(float deltaTime);
        void HoldEnd();
    }
}
