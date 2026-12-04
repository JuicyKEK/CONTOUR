using System;
using UnityEngine;

namespace Game.Scripts.LocationFloors.External.Data
{
    /// <summary>
    /// Комнаты, которые построение зон (LocationZonesController) считает одной зоной видимости: например, коридоры двух
    /// этажей, между которыми обвалился пол.
    /// </summary>
    [Serializable]
    public class LocationZoneMerge
    {
        [Tooltip("Имя общей зоны.")]
        public string Name;

        [Tooltip("Оболочки комнат (MeshRenderer), из которых получается одна зона.")]
        public Renderer[] Geometry;
    }
}
