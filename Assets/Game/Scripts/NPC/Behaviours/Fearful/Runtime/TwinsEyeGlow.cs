using System.Collections.Generic;
using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.Fearful
{
    /// <summary>
    /// Свечение глаз двойняшек: эмиссия материала тела (маска глаз в _EmissionMap, сила и цвет - только в материале,
    /// _EmissionColor). Здесь его только гасят: Apply(1) - как в материале (блока свойств нет), Apply(0..1) - цвет материала,
    /// умноженный на долю. Цвет читается из материала каждый раз, поэтому правка в инспекторе видна сразу.
    /// Рендереры ищутся по имени (окончания из rendererSuffixes) и материалу - ссылок нет, замена FBX их не ломает.
    /// </summary>
    public sealed class TwinsEyeGlow
    {
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        private readonly List<(Renderer Renderer, int Index)> m_Slots = new();
        private readonly MaterialPropertyBlock m_Block = new();
        private float m_Glow = -1f;

        public TwinsEyeGlow(Transform root, IReadOnlyList<string> rendererSuffixes, string materialName)
        {
            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                if (!HasSuffix(renderer.name, rendererSuffixes))
                {
                    continue;
                }

                var materials = renderer.sharedMaterials;

                for (int i = 0; i < materials.Length; i++)
                {
                    if (materials[i] != null && materials[i].name.StartsWith(materialName) && materials[i].HasProperty(EmissionColorId))
                    {
                        m_Slots.Add((renderer, i));
                    }
                }
            }
        }

        /// <summary>Сколько мест (рендерер + номер материала) найдено.</summary>
        public int SlotCount => m_Slots.Count;

        /// <summary>Сколько свечения сейчас: 1 - как в материале, 0 - темно, -1 - ещё не задавалось.</summary>
        public float Glow => m_Glow;

        /// <summary>Доля разрыва: 1 до fadeStart, к fadeStart + fadeSeconds - 0 (плавно).</summary>
        public static float Fade(float tearTime, float fadeStart, float fadeSeconds)
        {
            return 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((tearTime - fadeStart) / Mathf.Max(0.01f, fadeSeconds)));
        }

        public void Apply(float glow)
        {
            glow = Mathf.Clamp01(glow);

            // 1 и 0 не меняются от кадра к кадру; между ними цвет берётся из материала каждый кадр.
            if ((glow >= 1f || glow <= 0f) && Mathf.Approximately(glow, m_Glow))
            {
                return;
            }

            m_Glow = glow;

            foreach (var (renderer, index) in m_Slots)
            {
                if (renderer == null)
                {
                    continue;
                }

                if (glow >= 1f)
                {
                    renderer.SetPropertyBlock(null, index);
                    continue;
                }

                // _EmissionColor - HDR-свойство: в шейдер идёт как записано в материале (без перевода из gamma), поэтому и здесь
                // SetVector без .linear (замер 25.12: материал = блок с тем же числом; SetColor блока число переводит - не годится).
                var materials = renderer.sharedMaterials;
                var color = index < materials.Length && materials[index] != null ? materials[index].GetColor(EmissionColorId) : Color.black;
                m_Block.Clear();
                m_Block.SetVector(EmissionColorId, (Vector4)color * glow);
                renderer.SetPropertyBlock(m_Block, index);
            }
        }

        private static bool HasSuffix(string name, IReadOnlyList<string> suffixes)
        {
            for (int i = 0; i < suffixes.Count; i++)
            {
                if (!string.IsNullOrEmpty(suffixes[i]) && name.EndsWith(suffixes[i]))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
