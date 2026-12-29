using Game.Scripts.NPC.Runtime.Controllers;
using Game.Scripts.NPC.Runtime.Core;
using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.Common
{
    public static class NpcSearchAreaExtensions
    {
        // Точка на полу может лежать ровно на нижней грани коробки зоны.
        private const float FloorOffset = 0.3f;

        /// <summary>Точка на полу внутри зоны. Зона не задана - везде как внутри.</summary>
        public static bool ContainsFloorPoint(this NpcSearchArea searchArea, Vector3 floorPoint)
        {
            if (searchArea == null)
            {
                return true;
            }

            foreach (var area in searchArea.Colliders)
            {
                if (area.enabled && NpcZoneUtility.IsInside(area, floorPoint + Vector3.up * FloorOffset))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
