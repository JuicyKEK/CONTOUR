using UnityEngine;

namespace Game.Scripts.PlayerHands.Runtime.Data
{
    /// <summary>
    /// Как стоит одна рука в осях взгляда: плечо и запястье - от глаз, pole - куда торчит локоть, поворот кисти (z - пальцы,
    /// y - тыльная сторона).
    /// </summary>
    public readonly struct ArmPose
    {
        public readonly Vector3 Shoulder;
        public readonly Vector3 Pole;
        public readonly Vector3 Wrist;
        public readonly Quaternion Rotation;

        public ArmPose(Vector3 shoulder, Vector3 pole, Vector3 wrist, Quaternion rotation)
        {
            Shoulder = shoulder;
            Pole = pole;
            Wrist = wrist;
            Rotation = rotation;
        }

        public static ArmPose Lerp(in ArmPose from, in ArmPose to, float t)
        {
            return new ArmPose(
                Vector3.Lerp(from.Shoulder, to.Shoulder, t),
                Vector3.Lerp(from.Pole, to.Pole, t),
                Vector3.Lerp(from.Wrist, to.Wrist, t),
                Quaternion.Slerp(from.Rotation, to.Rotation, t));
        }
    }
}