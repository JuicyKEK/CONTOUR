using R3;

namespace Game.Scripts.Basement.Runtime.Interfaces
{
    /// <summary>
    /// Паровой двигатель в бойлерной: растопили углём - раскрутился и даёт ток на щиток. Даёт SteamEngineController.
    /// </summary>
    public interface ISteamEngine
    {
        /// <summary>Номер двигателя: 1 или 2 - какая лампочка на щитке его.</summary>
        int Number { get; }

        /// <summary>Уголь в топке горит.</summary>
        ReadOnlyReactiveProperty<bool> IsRunning { get; }

        /// <summary>Раскрутился и даёт ток.</summary>
        ReadOnlyReactiveProperty<bool> IsPowering { get; }

        /// <summary>Ход, 0..1: 0 - стоит, 1 - полный.</summary>
        float Speed { get; }
    }
}
