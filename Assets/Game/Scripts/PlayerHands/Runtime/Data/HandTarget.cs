using UnityEngine;

namespace Game.Scripts.PlayerHands.Runtime.Data
{
    /// <summary>
    /// Куда сейчас тянуться руке: место касания в мире и поворот кисти (z - куда смотрят пальцы, y - тыльная сторона).
    /// </summary>
    public readonly struct HandTarget
    {
        public readonly Vector3 Position;
        public readonly Quaternion Rotation;

        /// <summary>Насколько рука сейчас разжата и отведена от предмета (перехват), 0..1.</summary>
        public readonly float Open;

        public HandTarget(Vector3 position, Quaternion rotation, float open)
        {
            Position = position;
            Rotation = rotation;
            Open = open;
        }
    }
}