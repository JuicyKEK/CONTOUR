using UnityEngine;

namespace Game.Scripts.PlayerHands.Runtime.Core
{
    /// <summary>
    /// Обратная кинематика руки из двух костей: плечо и запястье на месте - где локоть.
    /// </summary>
    public static class TwoBoneSolver
    {
        /// <summary>
        /// Место локтя: сгибается в сторону pole. bend - куда локоть торчит (поперёк линии плечо - запястье, длиной 1).
        /// </summary>
        public static Vector3 SolveElbow(Vector3 shoulder, Vector3 wrist, Vector3 pole, float upper, float fore, out Vector3 bend)
        {
            Vector3 line = wrist - shoulder;
            float distance = line.magnitude;
            Vector3 along = distance > 0.0001f ? line / distance : Vector3.forward;
            bend = Vector3.ProjectOnPlane(pole, along);

            if (bend.sqrMagnitude < 0.0001f)
            {
                bend = Vector3.ProjectOnPlane(Mathf.Abs(along.y) < 0.9f ? Vector3.down : Vector3.right, along);
            }

            bend.Normalize();
            distance = Mathf.Clamp(distance, Mathf.Abs(upper - fore) + 0.001f, upper + fore - 0.0001f);
            float cos = Mathf.Clamp((upper * upper + distance * distance - fore * fore) / (2f * upper * distance), -1f, 1f);
            float sin = Mathf.Sqrt(1f - cos * cos);
            return shoulder + along * (upper * cos) + bend * (upper * sin);
        }
    }
}