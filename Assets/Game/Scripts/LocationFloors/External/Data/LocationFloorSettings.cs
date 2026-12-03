using System;
using UnityEngine;

namespace Game.Scripts.LocationFloors.External.Data
{
    /// <summary>
    /// Этаж локации в настройках LocationFloorsController.
    /// </summary>
    [Serializable]
    public class LocationFloorSettings
    {
        [Tooltip("Корневой объект этажа (например, Floor_6). Высота пола этажа - высота этого объекта.")]
        public GameObject Root;

        [Tooltip("Какие ещё этажи держать включёнными, пока игрок на этом этаже, кроме соседних: например, этаж, " +
                 "который отсюда виден через две дыры подряд.")]
        public GameObject[] AlsoActive;
    }
}
