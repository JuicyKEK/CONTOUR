using System;
using UnityEngine.Rendering.Universal;

namespace Game.Scripts.SettingsMenu.Core
{
    /// <summary>
    /// Сглаживание камеры игрока. По умолчанию (IsOverridden = false) - то, что стоит на самой камере.
    /// </summary>
    public readonly struct CameraAntialiasing : IEquatable<CameraAntialiasing>
    {
        public CameraAntialiasing(AntialiasingMode mode, AntialiasingQuality quality)
        {
            IsOverridden = true;
            Mode = mode;
            Quality = quality;
        }

        public bool IsOverridden { get; }
        public AntialiasingMode Mode { get; }
        public AntialiasingQuality Quality { get; }

        public bool Equals(CameraAntialiasing other)
        {
            return IsOverridden == other.IsOverridden && Mode == other.Mode && Quality == other.Quality;
        }

        public override bool Equals(object other)
        {
            return other is CameraAntialiasing antialiasing && Equals(antialiasing);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(IsOverridden, Mode, Quality);
        }
    }
}
