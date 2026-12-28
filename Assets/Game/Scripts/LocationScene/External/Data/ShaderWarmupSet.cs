using System;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering.Universal;

namespace Game.Scripts.LocationScene.External.Data
{
    /// <summary>
    /// Записанный набор состояний шейдеров для прогрева (ShaderWarmupController) и рендерер, на котором он записан.
    /// </summary>
    [Serializable]
    public class ShaderWarmupSet
    {
        [Tooltip("Записанный набор состояний шейдеров (.graphicsstate).")]
        [SerializeField] private GraphicsStateCollection m_Collection;

        [Tooltip("Рендерер URP, на котором записан набор: с другим рендерером набор не прогревается. Пусто - набор " +
                 "подходит к любому рендереру.")]
        [SerializeField] private ScriptableRendererData m_Renderer;

        public GraphicsStateCollection Collection => m_Collection;
        public ScriptableRendererData Renderer => m_Renderer;
    }
}
