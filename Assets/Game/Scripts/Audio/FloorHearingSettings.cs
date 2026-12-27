using System;
using UnityEngine;

namespace Game.Scripts.Audio
{
    /// <summary>
    /// Как источники слышно с других этажей (<see cref="FloorHearing"/>).
    /// </summary>
    [Serializable]
    public class FloorHearingSettings
    {
        [Tooltip("Высота этажа, м (жилой комплекс - 3.96). 0 - этажи не учитываются, слышно как обычно.")]
        [SerializeField, Min(0f)] private float m_FloorHeight;
        [Tooltip("С соседнего этажа слышно не дальше стольких метров (по прямой, вместе с перекрытием). Через этаж и дальше " +
                 "не слышно совсем.")]
        [SerializeField, Min(0f)] private float m_NextFloorDistance = 4.5f;

        public float FloorHeight => m_FloorHeight;
        public float NextFloorDistance => m_NextFloorDistance;
    }
}
