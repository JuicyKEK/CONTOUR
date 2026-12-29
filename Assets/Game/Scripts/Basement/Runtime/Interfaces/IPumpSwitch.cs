using R3;

namespace Game.Scripts.Basement.Runtime.Interfaces
{
    /// <summary>
    /// Рычаг насоса: переключён ли поток воды. О нём узнаёт сюжет (BasementStoryFlags), и
    /// граф меняет струи. Даёт PumpLeverController.
    /// </summary>
    public interface IPumpSwitch
    {
        ReadOnlyReactiveProperty<bool> IsSwitched { get; }
    }
}
