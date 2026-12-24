using System.Collections.Generic;
using Game.Scripts.LocationFloors.Runtime.Data;
using UnityEngine;

namespace Game.Scripts.LocationFloors.Runtime.Core
{
    /// <summary>
    /// Этажи локации снизу вверх: номер этажа (индекс), высота его пола и настройки. Высоты запоминаются один раз.
    /// </summary>
    public sealed class LocationFloorMap
    {
        private readonly List<LocationFloorSettings> m_Floors = new();
        private readonly List<float> m_Levels = new();

        public LocationFloorMap(List<LocationFloorSettings> floors, Object logContext)
        {
            foreach (var floor in floors)
            {
                if (floor == null || floor.Root == null)
                {
                    Debug.LogError("[LocationFloors] В списке этажей есть этаж без корневого объекта - он пропущен.", logContext);
                    continue;
                }

                m_Floors.Add(floor);
            }

            m_Floors.Sort((a, b) => a.Root.transform.position.y.CompareTo(b.Root.transform.position.y));

            foreach (var floor in m_Floors)
            {
                m_Levels.Add(floor.Root.transform.position.y);
            }
        }

        public int Count => m_Floors.Count;

        public LocationFloorSettings GetSettings(int floor)
        {
            return m_Floors[floor];
        }

        /// <summary>
        /// Высота пола этажа, метры.
        /// </summary>
        public float GetLevel(int floor)
        {
            return m_Levels[floor];
        }

        public string GetName(int floor)
        {
            return floor >= 0 && floor < m_Floors.Count ? m_Floors[floor].Root.name : "нет";
        }

        /// <summary>
        /// Самый верхний этаж, пол которого не выше этой высоты (ниже всех - нижний этаж).
        /// </summary>
        public int FindFloorAt(float height)
        {
            int floor = 0;

            for (int i = 1; i < m_Levels.Count; i++)
            {
                if (m_Levels[i] <= height)
                {
                    floor = i;
                }
            }

            return floor;
        }

        /// <summary>
        /// Номер этажа по его корневому объекту. -1 - такого этажа нет.
        /// </summary>
        public int IndexOf(GameObject root)
        {
            if (root == null)
            {
                return -1;
            }

            for (int i = 0; i < m_Floors.Count; i++)
            {
                if (m_Floors[i].Root == root)
                {
                    return i;
                }
            }

            return -1;
        }
    }
}
