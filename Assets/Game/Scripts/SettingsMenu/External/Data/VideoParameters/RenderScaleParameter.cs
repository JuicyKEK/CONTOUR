using System;
using Game.Scripts.SettingsMenu.Core;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Game.Scripts.SettingsMenu.Data
{
    [Serializable]
    public class RenderScaleLevel : VideoParameterLevel
    {
        [SerializeField, Range(0.1f, 1f)] private float m_Scale = 1f;

        public float Scale => m_Scale;
    }

    /// <summary>
    /// Масштаб рендера: картинка считается меньше разрешения экрана и растягивается до него.
    /// </summary>
    [CreateAssetMenu(fileName = "RenderScale", menuName = "Game/Settings/Video Parameters/Render Scale")]
    public class RenderScaleParameter : VideoParameter<RenderScaleLevel>
    {
        [Tooltip("Чем растягивать картинку. Auto при масштабе 50% даёт крупные квадраты (без сглаживания между пикселями).")]
        [SerializeField] private UpscalingFilterSelection m_UpscalingFilter = UpscalingFilterSelection.FSR;

        protected override void ApplyLevel(RenderScaleLevel level, IVideoQualityTarget target)
        {
            target.Pipeline.renderScale = level.Scale;
            target.Pipeline.upscalingFilter = m_UpscalingFilter;
        }
    }
}
