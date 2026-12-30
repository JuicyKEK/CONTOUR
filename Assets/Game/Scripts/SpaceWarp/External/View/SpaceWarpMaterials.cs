using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Game.Scripts.SpaceWarp.View
{
    /// <summary>
    /// Стоит на корне всего, что гнётся вместе с местом. При запуске подменяет у предметов под собой материалы на
    /// Universal Render Pipeline/Lit копиями с гнущимся шейдером: одна копия на материал, исходники не меняются, копии живут до конца сцены.
    /// </summary>
    public class SpaceWarpMaterials : MonoBehaviour
    {
        private const string LitShaderName = "Universal Render Pipeline/Lit";

        [Tooltip("Шейдер CONTOUR/SpaceWarp/Lit.")]
        [SerializeField] private Shader m_Shader;

        private readonly Dictionary<Material, Material> m_Copies = new();
        private readonly HashSet<string> m_Skipped = new();

        private void Awake()
        {
            Apply(gameObject);

            if (m_Skipped.Count > 0)
            {
                Debug.Log($"[SpaceWarp] Не гнутся, шейдер не {LitShaderName}: {string.Join("; ", m_Skipped.OrderBy(name => name))}", this);
            }
        }

        private void OnDestroy()
        {
            foreach (var copy in m_Copies.Values)
            {
                Destroy(copy);
            }

            m_Copies.Clear();
        }

        /// <summary>Подменить материалы у того, что появилось уже во время игры.</summary>
        public void Apply(GameObject root)
        {
            foreach (var target in root.GetComponentsInChildren<Renderer>(true))
            {
                var materials = target.sharedMaterials;
                bool isChanged = false;

                for (int i = 0; i < materials.Length; i++)
                {
                    var copy = GetCopy(materials[i]);

                    if (copy != null)
                    {
                        materials[i] = copy;
                        isChanged = true;
                    }
                }

                if (isChanged)
                {
                    target.sharedMaterials = materials;
                }
            }
        }

        private Material GetCopy(Material source)
        {
            if (source == null || source.shader == m_Shader)
            {
                return null;
            }

            if (m_Copies.TryGetValue(source, out var copy))
            {
                return copy;
            }

            if (source.shader.name != LitShaderName)
            {
                m_Skipped.Add($"{source.name} ({source.shader.name})");

                return null;
            }

            copy = new Material(source) { name = source.name + " (SpaceWarp)" };
            copy.shader = m_Shader;
            // Очередь отрисовки и ключевые слова - явно, чтобы не зависеть от того, что Unity сохранит при смене шейдера.
            copy.shaderKeywords = source.shaderKeywords;
            copy.renderQueue = source.renderQueue;
            m_Copies.Add(source, copy);

            return copy;
        }
    }
}
