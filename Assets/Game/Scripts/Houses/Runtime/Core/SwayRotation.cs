using UnityEngine;

namespace Game.Scripts.Houses.Runtime.Core
{
    /// <summary>
    /// Наклон вектором (куда ушёл низ, длина - градусы) и поворотом - туда и обратно.
    /// </summary>
    public static class SwayRotation
    {
        public static Quaternion FromLean(Vector3 lean)
        {
            float degrees = lean.magnitude;
            return degrees < 0.0001f ? Quaternion.identity : Quaternion.AngleAxis(degrees, Vector3.Cross(Vector3.down, lean / degrees));
        }

        public static Vector3 ToLean(Quaternion rotation)
        {
            var down = rotation * Vector3.down;
            var side = new Vector3(down.x, 0f, down.z);
            return side.normalized * Vector3.Angle(Vector3.down, down);
        }

        /// <summary>Тот же поворот, но сильнее или слабее в factor раз.</summary>
        public static Quaternion Scale(Quaternion rotation, float factor)
        {
            return Quaternion.SlerpUnclamped(Quaternion.identity, rotation, factor);
        }
    }
}
