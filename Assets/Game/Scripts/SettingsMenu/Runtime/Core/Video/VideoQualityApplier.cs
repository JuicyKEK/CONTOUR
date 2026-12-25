using System;
using System.Collections.Generic;
using Game.Scripts.SettingsMenu.Data;
using R3;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace Game.Scripts.SettingsMenu.Core
{
    /// <summary>
    /// Применяет уровни параметров графики. Ассеты проекта не меняет: если параметрам нужен другой URP-ассет, создаёт его копию
    /// на время игры, а если все параметры максимальные - возвращает ассет проекта.
    /// </summary>
    public class VideoQualityApplier : IVideoQualityTarget, IDisposable
    {
        private readonly UniversalRenderPipelineAsset m_ProjectPipeline;
        private readonly Dictionary<string, Action> m_RestoreProjectValue = new();
        private readonly HashSet<string> m_Overridden = new();
        private readonly ReactiveProperty<CameraAntialiasing> m_Antialiasing = new();

        private UniversalRenderPipelineAsset m_PipelineCopy;
        private CameraAntialiasing m_NextAntialiasing;

        public VideoQualityApplier()
        {
            m_ProjectPipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        }

        public ReadOnlyReactiveProperty<CameraAntialiasing> Antialiasing => m_Antialiasing;

        public UniversalRenderPipelineAsset Pipeline
        {
            get
            {
                if (m_PipelineCopy == null)
                {
                    m_PipelineCopy = Object.Instantiate(m_ProjectPipeline);
                    m_PipelineCopy.name = m_ProjectPipeline.name + " (настройки игрока)";
                }

                return m_PipelineCopy;
            }
        }

        public void Apply(IEnumerable<(VideoParameter Parameter, int Level)> levels)
        {
            var previousCopy = m_PipelineCopy;
            m_PipelineCopy = null;
            m_NextAntialiasing = default;
            m_Overridden.Clear();

            foreach (var (parameter, level) in levels)
            {
                parameter.Apply(level, this);
            }

            foreach (var pair in m_RestoreProjectValue)
            {
                if (!m_Overridden.Contains(pair.Key))
                {
                    pair.Value();
                }
            }

            UsePipeline(m_PipelineCopy != null ? m_PipelineCopy : m_ProjectPipeline);

            // Удалять прежнюю копию сразу, а не позже: вместе с ней URP сбрасывает текущий рендер, и он создался бы дважды.
            if (previousCopy != null)
            {
                Object.Destroy(previousCopy);
            }

            m_Antialiasing.Value = m_NextAntialiasing;
        }

        public void OverwritePipeline(object fields)
        {
            JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(fields), Pipeline);
        }

        public void SetRenderer(ScriptableRendererData renderer)
        {
            int index = FindRenderer(renderer);

            if (index < 0)
            {
                Debug.LogError($"[SettingsMenu] Рендерера '{(renderer != null ? renderer.name : "null")}' нет в списке " +
                               $"рендереров '{m_ProjectPipeline.name}' - остаётся рендерер проекта.", m_ProjectPipeline);
                return;
            }

            OverwritePipeline(new DefaultRendererField { m_DefaultRendererIndex = index });
        }

        public void SetAntialiasing(AntialiasingMode mode, AntialiasingQuality quality)
        {
            m_NextAntialiasing = new CameraAntialiasing(mode, quality);
        }

        public void Override<T>(string key, Func<T> read, Action<T> write, T value)
        {
            if (!m_RestoreProjectValue.ContainsKey(key))
            {
                T projectValue = read();
                m_RestoreProjectValue.Add(key, () => write(projectValue));
            }

            m_Overridden.Add(key);
            write(value);
        }

        public void Dispose()
        {
            Apply(Array.Empty<(VideoParameter, int)>());
            m_Antialiasing.Dispose();
        }

        private static void UsePipeline(UniversalRenderPipelineAsset pipeline)
        {
            if (QualitySettings.renderPipeline != pipeline)
            {
                QualitySettings.renderPipeline = pipeline;
            }
        }

        private int FindRenderer(ScriptableRendererData renderer)
        {
            var renderers = m_ProjectPipeline.rendererDataList;

            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderer != null && renderers[i] == renderer)
                {
                    return i;
                }
            }

            return -1;
        }

        // Имя - как у поля UniversalRenderPipelineAsset: открытого свойства для него в URP нет.
        [Serializable]
        private class DefaultRendererField
        {
            public int m_DefaultRendererIndex;
        }
    }
}
