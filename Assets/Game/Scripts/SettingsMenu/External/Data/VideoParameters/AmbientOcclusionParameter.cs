using System;
using Game.Scripts.SettingsMenu.Core;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Game.Scripts.SettingsMenu.Data
{
    [Serializable]
    public class AmbientOcclusionLevel : VideoParameterLevel
    {
        [Tooltip("Рендерер с нужным состоянием SSAO. Должен быть в списке рендереров PC_RPAsset, " +
                 "иначе нужных шейдеров не будет в билде.")]
        [SerializeField] private ScriptableRendererData m_Renderer;

        public ScriptableRendererData Renderer => m_Renderer;
    }

    /// <summary>
    /// Затенение углов (SSAO). Выключается сменой рендерера, а не галочкой в нём: шейдеры "без SSAO" попадают в билд,
    /// только если в списке URP-ассета есть рендерер без него.
    /// </summary>
    [CreateAssetMenu(fileName = "AmbientOcclusion", menuName = "Game/Settings/Video Parameters/Ambient Occlusion")]
    public class AmbientOcclusionParameter : VideoParameter<AmbientOcclusionLevel>
    {
        protected override void ApplyLevel(AmbientOcclusionLevel level, IVideoQualityTarget target)
        {
            target.SetRenderer(level.Renderer);
        }
    }
}
