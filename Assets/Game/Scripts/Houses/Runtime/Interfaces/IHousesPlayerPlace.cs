using AZE.AdvancedFirstPerson;
using UnityEngine;

namespace Game.Scripts.Houses.Runtime.Interfaces
{
    /// <summary>
    /// Где игрок в подвешенных домах. Даёт HousesPlayerPlaceController.
    /// </summary>
    public interface IHousesPlayerPlace
    {
        /// <summary>null - игрока на сцене нет.</summary>
        PlayerMovementStateMachine Player { get; }

        /// <summary>Где стоят ноги игрока.</summary>
        Vector3 Feet { get; }

        /// <summary>Игрок в этой локации.</summary>
        bool IsInArea { get; }

        /// <summary>Там, где дом ещё не качается (балкон у двери, первый уступ).</summary>
        bool IsAtRest { get; }

        /// <summary>В укрытии: впадина или этаж.</summary>
        bool IsSheltered { get; }

        /// <summary>На этаже, внутри дома.</summary>
        bool IsIndoors { get; }

        /// <summary>Уступ, у которого игрок. null - не у уступа или в укрытии.</summary>
        IColossusLedge Ledge { get; }
    }
}
