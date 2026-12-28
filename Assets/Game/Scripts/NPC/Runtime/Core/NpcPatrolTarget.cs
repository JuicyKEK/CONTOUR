using UnityEngine;

namespace Game.Scripts.NPC.Runtime.Core
{
    /// <summary>
    /// Куда бот идёт в обходе дальше: к точке своего маршрута или просто в место на полу (там он ничего не делает - дошёл и
    /// снова выбирает).
    /// </summary>
    public readonly struct NpcPatrolTarget
    {
        private NpcPatrolTarget(bool isRoutePoint, int index, Vector3 place)
        {
            IsRoutePoint = isRoutePoint;
            Index = index;
            Place = place;
        }

        public bool IsRoutePoint { get; }

        /// <summary>Индекс точки маршрута: дальше обход идёт от неё.</summary>
        public int Index { get; }

        public Vector3 Place { get; }

        public static NpcPatrolTarget RoutePoint(int index)
        {
            return new NpcPatrolTarget(true, index, default);
        }

        public static NpcPatrolTarget At(Vector3 place)
        {
            return new NpcPatrolTarget(false, 0, place);
        }
    }
}
