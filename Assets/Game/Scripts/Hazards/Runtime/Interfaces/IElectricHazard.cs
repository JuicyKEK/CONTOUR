using R3;

namespace Game.Scripts.Hazards.Runtime.Interfaces
{
    /// <summary>
    /// Провода под током у ямы: пока ток есть, игрок, подошедший к яме, погибает от удара током. Ток пропадает вместе
    /// с проводами, когда заражение зоны доходит до появления моста через яму.
    /// </summary>
    public interface IElectricHazard
    {
        /// <summary>
        /// Ток есть: провода на месте и искрят, подходить к яме смертельно. False - проводов нет, подойти можно.
        /// </summary>
        ReadOnlyReactiveProperty<bool> IsLive { get; }

        /// <summary>
        /// Игрока бьёт током: управление отобрано, через <see cref="ShockDuration"/> секунд экран темнеет и игра
        /// возвращается к последнему сохранению.
        /// </summary>
        ReadOnlyReactiveProperty<bool> IsShocking { get; }

        /// <summary>
        /// Сколько секунд игрока бьёт током до затемнения экрана - на это время рассчитана анимация разряда.
        /// </summary>
        float ShockDuration { get; }
    }
}
