using UnityEngine;

namespace Game.Scripts.Player.Runtime.Data
{
    /// <summary>Шум, который издал игрок: где и на каком расстоянии (м) его слышно.</summary>
    public readonly struct PlayerNoise
    {
        public readonly Vector3 Position;
        public readonly float Radius;

        public PlayerNoise(Vector3 position, float radius)
        {
            Position = position;
            Radius = radius;
        }
    }
}
