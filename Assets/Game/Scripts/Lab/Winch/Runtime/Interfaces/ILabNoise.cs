using UnityEngine;

namespace Game.Scripts.Lab.Runtime.Interfaces
{
    /// <summary>
    /// Шум механизма лаборатории, который слышат монстры (ChainedSuit): лебёдка, пока её заводят, пока стреляет зажим и
    /// пока сматывается цепь. Монстр слышит его, если ближе Radius (по полу) и шум идёт сейчас.
    /// </summary>
    public interface ILabNoise
    {
        /// <summary>Куда идёт услышавший.</summary>
        Vector3 Position { get; }

        /// <summary>На сколько метров по полу слышно сейчас.</summary>
        float Radius { get; }

        /// <summary>Шум идёт сейчас.</summary>
        bool IsSounding { get; }
    }
}
