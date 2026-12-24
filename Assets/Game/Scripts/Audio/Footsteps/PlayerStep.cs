using UnityEngine;

namespace Game.Scripts.Audio.Footsteps
{
    /// <summary>Как игрок сделал шаг.</summary>
    public enum PlayerGait
    {
        Walk = 0,
        Sprint = 1,
        Crouch = 2,

        /// <summary>Приземлился после прыжка или падения.</summary>
        Landing = 3
    }

    /// <summary>Прозвучавший шаг игрока: как сделан, где и по какой поверхности.</summary>
    public readonly struct PlayerStep
    {
        public readonly PlayerGait Gait;
        public readonly Vector3 Position;
        public readonly FootstepSurfaceSO Surface;

        public PlayerStep(PlayerGait gait, Vector3 position, FootstepSurfaceSO surface)
        {
            Gait = gait;
            Position = position;
            Surface = surface;
        }
    }
}
