using System;
using Game.Scripts.SettingsMenu.Core;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Game.Scripts.SettingsMenu.Data
{
    [Serializable]
    public class ShadowLevel : VideoParameterLevel
    {
        [Header("Лампы и фонарь")]
        [Tooltip("Размер общей карты теней всех ламп.")]
        [SerializeField] private int m_AdditionalShadowmapSize = 4096;

        [Tooltip("Размер тени одной лампы с качеством Low, Medium и High.")]
        [SerializeField] private int m_LowTierSize = 256;
        [SerializeField] private int m_MediumTierSize = 512;
        [SerializeField] private int m_HighTierSize = 1024;

        [Header("Солнце")]
        [SerializeField] private int m_MainShadowmapSize = 4096;
        [SerializeField, Range(1, 4)] private int m_CascadeCount = 4;

        [Header("Общее")]
        [SerializeField, Min(0f)] private float m_Distance = 20f;
        [SerializeField] private SoftShadowQuality m_SoftShadowQuality = SoftShadowQuality.Medium;

        public int AdditionalShadowmapSize => m_AdditionalShadowmapSize;
        public int LowTierSize => m_LowTierSize;
        public int MediumTierSize => m_MediumTierSize;
        public int HighTierSize => m_HighTierSize;
        public int MainShadowmapSize => m_MainShadowmapSize;
        public int CascadeCount => m_CascadeCount;
        public float Distance => m_Distance;
        public SoftShadowQuality SoftShadowQuality => m_SoftShadowQuality;
    }

    /// <summary>
    /// Чёткость и дальность теней. Совсем выключить тени нельзя: шейдеров без теней в билде нет, URP их вырезает.
    /// </summary>
    [CreateAssetMenu(fileName = "Shadows", menuName = "Game/Settings/Video Parameters/Shadows")]
    public class ShadowParameter : VideoParameter<ShadowLevel>
    {
        protected override void ApplyLevel(ShadowLevel level, IVideoQualityTarget target)
        {
            target.Pipeline.additionalLightsShadowmapResolution = level.AdditionalShadowmapSize;
            target.Pipeline.mainLightShadowmapResolution = level.MainShadowmapSize;
            target.Pipeline.shadowCascadeCount = level.CascadeCount;
            target.Pipeline.shadowDistance = level.Distance;

            target.OverwritePipeline(new PipelineFields
            {
                m_AdditionalLightsShadowResolutionTierLow = level.LowTierSize,
                m_AdditionalLightsShadowResolutionTierMedium = level.MediumTierSize,
                m_AdditionalLightsShadowResolutionTierHigh = level.HighTierSize,
                m_SoftShadowQuality = level.SoftShadowQuality
            });
        }

        // Имена - как у полей UniversalRenderPipelineAsset: открытых свойств для них в URP нет.
        [Serializable]
        private class PipelineFields
        {
            public int m_AdditionalLightsShadowResolutionTierLow;
            public int m_AdditionalLightsShadowResolutionTierMedium;
            public int m_AdditionalLightsShadowResolutionTierHigh;
            public SoftShadowQuality m_SoftShadowQuality;
        }
    }
}
