using UnityEngine;

namespace Game.Scripts.Houses.Runtime.Core
{
    /// <summary>
    /// Место, заданное коробкой: спрашивают, есть ли в ней точка (ноги игрока). Событий входа и выхода нет, поэтому они не
    /// теряются, когда игрок появился прямо внутри или сцена вокруг него сменилась.
    /// </summary>
    public static class BoxArea
    {
        public static bool Contains(BoxCollider box, Vector3 point)
        {
            if (box == null)
            {
                return false;
            }

            var local = box.transform.InverseTransformPoint(point) - box.center;
            var half = box.size * 0.5f;
            return Mathf.Abs(local.x) <= half.x && Mathf.Abs(local.y) <= half.y && Mathf.Abs(local.z) <= half.z;
        }
    }
}
