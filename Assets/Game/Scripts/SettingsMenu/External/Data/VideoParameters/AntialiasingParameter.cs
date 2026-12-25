using System;
using Game.Scripts.SettingsMenu.Core;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Game.Scripts.SettingsMenu.Data
{
    [Serializable]
    public class AntialiasingLevel : VideoParameterLevel
    {
        [SerializeField] private AntialiasingMode m_Mode = AntialiasingMode.FastApproximateAntialiasing;

        [Tooltip("Только для SMAA.")]
        [SerializeField] private AntialiasingQuality m_Quality = AntialiasingQuality.High;

        public AntialiasingMode Mode => m_Mode;
        public AntialiasingQuality Quality => m_Quality;
    }

    /// <summary>
    /// Сглаживание краёв. Оно задаётся не в URP-ассете, а на камере игрока
    /// (<see cref="Controllers.CameraAntialiasingController"/>).
    /// </summary>
    [CreateAssetMenu(fileName = "Antialiasing", menuName = "Game/Settings/Video Parameters/Antialiasing")]
    public class AntialiasingParameter : VideoParameter<AntialiasingLevel>
    {
        protected override void ApplyLevel(AntialiasingLevel level, IVideoQualityTarget target)
        {
            target.SetAntialiasing(level.Mode, level.Quality);
        }
    }
}
