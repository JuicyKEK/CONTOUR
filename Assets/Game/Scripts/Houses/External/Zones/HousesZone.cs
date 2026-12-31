using System;
using Game.Scripts.Houses.Runtime.Core;
using UnityEngine;

namespace Game.Scripts.Houses.Zones
{
    /// <summary>
    /// Место в подвешенных домах - одна или несколько коробок. Стоят ли в нём ноги игрока, спрашивают контроллеры каждый
    /// кадр. Коробки могут быть выключены: физика им не нужна.
    /// </summary>
    public abstract class HousesZone : MonoBehaviour
    {
        [Tooltip("Коробки места. Пусто - берутся все на этом объекте и под ним.")]
        [SerializeField] private BoxCollider[] m_Boxes = Array.Empty<BoxCollider>();

        protected BoxCollider[] Boxes
        {
            get
            {
                if (m_Boxes == null || m_Boxes.Length == 0)
                {
                    m_Boxes = GetComponentsInChildren<BoxCollider>(true);
                }

                return m_Boxes;
            }
        }

        public bool Contains(Vector3 feet)
        {
            foreach (var box in Boxes)
            {
                if (box != null && BoxArea.Contains(box, feet))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
