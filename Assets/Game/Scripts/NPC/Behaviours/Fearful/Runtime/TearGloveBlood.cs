using UnityEngine;
using UnityEngine.Rendering;

namespace Game.Scripts.NPC.Behaviours.Fearful
{
    /// <summary>
    /// Кровь на перчатке правой руки в разрыве двойняшек: тонкий прозрачный слой (меш GloveBlood из выгрузки - те же кости и
    /// bindposes, что у рендерера рук Arms) поверх перчатки. Создаётся ребёнком модели рук разрыва (только у неё: у игрока и
    /// у других рук его нет), с костями и корнем костей рендерера рук - едет с рукой без своей анимации, пропадает вместе с
    /// руками (руки выключены, разрыв прерван, сцена выгружена). Слой света, слой объекта и тени - как у рук: лампа убийства
    /// светит на него так же. Прозрачный слой не пишет глубину - рука его заслоняет, сквозь руку он не виден. Мерцает с
    /// перчаткой - Surface Lift поднимает его над ней по нормалям (копия меша, общий меш не меняется).
    /// </summary>
    public sealed class TearGloveBlood
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private readonly GameObject m_Object;
        private readonly SkinnedMeshRenderer m_Renderer;
        private readonly Mesh m_OwnMesh;
        private readonly MaterialPropertyBlock m_Block = new();
        private readonly Color m_BaseColor = Color.white;
        private float m_Alpha = -1f;

        /// <summary>Слой создан (нашёлся рендерер рук с теми же костями).</summary>
        public bool IsReady => m_Renderer != null;

        /// <summary>Сколько крови видно: 0 - нет, 1 - вся (для отладки и проверок).</summary>
        public float Alpha => m_Alpha;

        public SkinnedMeshRenderer Renderer => m_Renderer;

        public TearGloveBlood(GameObject hands, string armsName, Mesh mesh, Material material, float surfaceLift)
        {
            if (hands == null || mesh == null || material == null)
            {
                return;
            }

            var arms = FindArms(hands, armsName, mesh.bindposes.Length);

            if (arms == null)
            {
                Debug.LogWarning($"[NPC] '{hands.name}': у рук разрыва нет рендерера '{armsName}' с {mesh.bindposes.Length} костями - " +
                                 "крови на перчатке не будет.", hands);
                return;
            }

            var used = mesh;

            if (surfaceLift > 0f)
            {
                m_OwnMesh = Object.Instantiate(mesh);
                m_OwnMesh.name = mesh.name + "_Lifted";
                var vertices = m_OwnMesh.vertices;
                var normals = m_OwnMesh.normals;

                for (int i = 0; i < vertices.Length && i < normals.Length; i++)
                {
                    vertices[i] += normals[i] * surfaceLift;
                }

                m_OwnMesh.vertices = vertices;
                used = m_OwnMesh;
            }

            m_Object = new GameObject("TearGloveBlood");
            m_Object.transform.SetParent(arms.transform.parent, false);
            m_Object.transform.SetLocalPositionAndRotation(arms.transform.localPosition, arms.transform.localRotation);
            m_Object.transform.localScale = arms.transform.localScale;
            m_Object.layer = arms.gameObject.layer;

            m_Renderer = m_Object.AddComponent<SkinnedMeshRenderer>();
            m_Renderer.sharedMesh = used;
            m_Renderer.bones = arms.bones;
            m_Renderer.rootBone = arms.rootBone;
            m_Renderer.localBounds = arms.localBounds;
            m_Renderer.updateWhenOffscreen = arms.updateWhenOffscreen;
            m_Renderer.quality = arms.quality;
            m_Renderer.sharedMaterial = material;
            m_Renderer.shadowCastingMode = ShadowCastingMode.Off;
            m_Renderer.receiveShadows = arms.receiveShadows;
            m_Renderer.renderingLayerMask = arms.renderingLayerMask;
            m_Renderer.lightProbeUsage = arms.lightProbeUsage;
            m_Renderer.reflectionProbeUsage = arms.reflectionProbeUsage;
            m_Renderer.probeAnchor = arms.probeAnchor;

            if (material.HasProperty(BaseColorId))
            {
                m_BaseColor = material.GetColor(BaseColorId);
            }

            SetAlpha(0f);
        }

        /// <summary>Сколько крови видно: 0 - слой выключен, 1 - как в материале.</summary>
        public void SetAlpha(float alpha)
        {
            if (m_Renderer == null)
            {
                return;
            }

            alpha = Mathf.Clamp01(alpha);

            if (Mathf.Approximately(alpha, m_Alpha))
            {
                return;
            }

            m_Alpha = alpha;
            m_Renderer.enabled = alpha > 0f;

            if (alpha > 0f)
            {
                var color = m_BaseColor;
                color.a *= alpha;
                m_Block.SetColor(BaseColorId, color);
                m_Renderer.SetPropertyBlock(m_Block);
            }
        }

        public void Destroy()
        {
            if (m_Object != null)
            {
                Object.Destroy(m_Object);
            }

            if (m_OwnMesh != null)
            {
                Object.Destroy(m_OwnMesh);
            }
        }

        // Рендерер рук: по имени, иначе первый с тем же числом костей (bindposes слоя - те же, что у рук).
        private static SkinnedMeshRenderer FindArms(GameObject hands, string armsName, int boneCount)
        {
            SkinnedMeshRenderer sameCount = null;

            foreach (var renderer in hands.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (renderer.sharedMesh == null || renderer.bones.Length != boneCount)
                {
                    continue;
                }

                if (renderer.name == armsName)
                {
                    return renderer;
                }

                sameCount ??= renderer;
            }

            return sameCount;
        }
    }
}
