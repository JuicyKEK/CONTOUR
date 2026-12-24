using UnityEngine;

namespace Game.Scripts.LocationFloors.Runtime.Data
{
    /// <summary>
    /// Часть этажа в игре: на каких этажах она нужна и включена ли сейчас.
    /// </summary>
    public sealed class LocationFloorPartState
    {
        public GameObject Part;
        public int LowestFloor;
        public int HighestFloor;
        public bool IsOn;
        // Этажи, в Kept Objects которых входит часть (индекс - этаж); null - ни в какие.
        public bool[] KeptBy;

        public bool IsOnFloor(int floor)
        {
            return LowestFloor <= floor && floor <= HighestFloor;
        }
    }
}
