using System;
using System.Collections.Generic;
using Game.Scripts.ItemInspection.Controllers;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Game.Scripts.ItemInspection.View
{
    /// <summary>
    /// Копия внешнего вида предмета на один осмотр: все включённые MeshRenderer (и SkinnedMeshRenderer - запечённым мешем)
    /// с теми же материалами, на слое осмотра, без теней. Корень копии - в центре габаритов предмета, вокруг него предмет и
    /// вращается. Части из статического батча (предмет помечен Static) объектами не копируются - они рисуются прямо перед
    /// рендером камеры осмотра. Модель с анимацией осмотра копируется вместе со своим деревом
    /// (<see cref="ItemInspectionAnimatedCopy"/>).
    /// </summary>
    public sealed class ItemInspectionCopy : IDisposable
    {
        /// <summary>
        /// Часть предмета из статического батча: её меш - общий склеенный меш куска сцены (вершины уже в мировых
        /// координатах), а сама часть - лишь диапазон его сабмешей. Такую часть не скопировать объектом с
        /// MeshRenderer - она рисуется каждый кадр через Graphics.RenderMesh.
        /// </summary>
        private struct BatchedPart
        {
            public Mesh Mesh;
            public int SubMesh;
            public Material Material;
            // Из пространства вершин склеенного меша - в локальное пространство корня копии.
            public Matrix4x4 MeshToRoot;
        }

        private readonly Camera m_Camera;
        private readonly int m_Layer;
        private readonly List<Mesh> m_BakedMeshes = new();
        private readonly List<BatchedPart> m_BatchedParts = new();

        // Часть копии, которая двигается. null - у предмета нет анимации осмотра.
        private ItemInspectionAnimatedCopy m_AnimatedCopy;
        private Bounds m_Bounds;
        private bool m_HasBounds;

        /// <summary>
        /// null - у предмета нет видимых мешей.
        /// </summary>
        public static ItemInspectionCopy TryCreate(GameObject source, Camera camera, int layer)
        {
            var copy = new ItemInspectionCopy(camera, layer);

            if (!copy.Build(source))
            {
                Debug.LogWarning($"[ItemInspection] У предмета '{source.name}' нет видимых мешей - осмотра не будет.", source);
                return null;
            }

            // Из Update части батча рисовать нельзя: вызовы RenderMesh в редакторе теряются, когда окно Game
            // перерисовывается без кадра игрового цикла, - предмет пропадал.
            RenderPipelineManager.beginCameraRendering += copy.OnBeginCameraRendering;
            return copy;
        }

        private ItemInspectionCopy(Camera camera, int layer)
        {
            m_Camera = camera;
            m_Layer = layer;
        }

        /// <summary>
        /// Корень копии. null - её кто-то удалил (выгрузка сцены).
        /// </summary>
        public Transform Root { get; private set; }

        /// <summary>
        /// Радиус описанной вокруг предмета сферы, метры.
        /// </summary>
        public float Radius { get; private set; }

        /// <summary>
        /// Секунда клипа осмотра, на которой сейчас копия. Клипа нет - 0.
        /// </summary>
        public float ClipTime => m_AnimatedCopy != null ? m_AnimatedCopy.ClipTime : 0f;

        /// <summary>
        /// Объект копии, который повторяет объект модели. null - такого в копии нет.
        /// </summary>
        public Transform FindCopy(Transform modelNode)
        {
            return m_AnimatedCopy?.FindCopy(modelNode);
        }

        /// <summary>
        /// Продвигает клип осмотра на deltaTime: animationWeight 0 - копия стоит как сам предмет, 1 - как в клипе.
        /// </summary>
        public void UpdatePose(float deltaTime, float animationWeight)
        {
            m_AnimatedCopy?.UpdatePose(deltaTime, animationWeight);
        }

        public void Dispose()
        {
            RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
            m_AnimatedCopy?.Dispose();
            m_AnimatedCopy = null;

            if (Root != null)
            {
                Object.Destroy(Root.gameObject);
            }

            Root = null;

            foreach (var mesh in m_BakedMeshes)
            {
                if (mesh != null)
                {
                    Object.Destroy(mesh);
                }
            }

            m_BakedMeshes.Clear();
            m_BatchedParts.Clear();
        }

        private bool Build(GameObject source)
        {
            var parts = new List<KeyValuePair<Renderer, Mesh>>();
            var batchedRenderers = new List<MeshRenderer>();
            m_AnimatedCopy = ItemInspectionAnimatedCopy.TryCreate(source, m_Layer);

            if (m_AnimatedCopy != null)
            {
                EncapsulateBounds(m_AnimatedCopy.RestBounds);
            }

            CollectParts(source, parts, batchedRenderers);

            if (!m_HasBounds)
            {
                return false;
            }

            Root = new GameObject("InspectedItem_" + source.name) { layer = m_Layer }.transform;
            Root.SetPositionAndRotation(m_Bounds.center, source.transform.rotation);
            m_AnimatedCopy?.AttachTo(Root);

            foreach (var batchedRenderer in batchedRenderers)
            {
                AddBatchedParts(batchedRenderer);
            }

            foreach (var part in parts)
            {
                AddPart(part.Key, part.Value);
            }

            Radius = Mathf.Max(m_Bounds.extents.magnitude, 0.01f);
            return true;
        }

        private void CollectParts(GameObject source, List<KeyValuePair<Renderer, Mesh>> parts, List<MeshRenderer> batchedRenderers)
        {
            foreach (var sourceRenderer in source.GetComponentsInChildren<Renderer>(false))
            {
                if (!sourceRenderer.enabled || (m_AnimatedCopy != null && m_AnimatedCopy.Contains(sourceRenderer)))
                {
                    continue;
                }

                Mesh mesh = null;

                if (sourceRenderer is MeshRenderer batchedRenderer && batchedRenderer.isPartOfStaticBatch)
                {
                    // MeshFilter такой части держит склеенный меш всего куска сцены: копировать его объектом нельзя.
                    if (batchedRenderer.TryGetComponent(out MeshFilter batchedFilter) && batchedFilter.sharedMesh != null)
                    {
                        batchedRenderers.Add(batchedRenderer);
                        EncapsulateBounds(sourceRenderer.bounds);
                    }

                    continue;
                }

                if (sourceRenderer is MeshRenderer && sourceRenderer.TryGetComponent(out MeshFilter meshFilter))
                {
                    mesh = meshFilter.sharedMesh;
                }
                else if (sourceRenderer is SkinnedMeshRenderer skinned)
                {
                    mesh = new Mesh();
                    skinned.BakeMesh(mesh);
                    m_BakedMeshes.Add(mesh);
                }

                if (mesh == null)
                {
                    continue;
                }

                parts.Add(new KeyValuePair<Renderer, Mesh>(sourceRenderer, mesh));
                EncapsulateBounds(sourceRenderer.bounds);
            }
        }

        private void EncapsulateBounds(Bounds add)
        {
            if (m_HasBounds)
            {
                m_Bounds.Encapsulate(add);
            }
            else
            {
                m_Bounds = add;
                m_HasBounds = true;
            }
        }

        private void AddBatchedParts(MeshRenderer batchedRenderer)
        {
            var mesh = batchedRenderer.GetComponent<MeshFilter>().sharedMesh;
            var materials = batchedRenderer.sharedMaterials;
            // Вершины склеенного меша статического батча (флаг Static у объекта) - в мировых координатах.
            // Батчи, собранные из кода через StaticBatchingUtility.Combine с корнем, в проекте не используются
            // (у них вершины в координатах корня).
            var meshToRoot = Root.worldToLocalMatrix;

            for (int i = 0; i < materials.Length; i++)
            {
                int subMesh = batchedRenderer.subMeshStartIndex + i;

                if (materials[i] == null || subMesh >= mesh.subMeshCount)
                {
                    continue;
                }

                m_BatchedParts.Add(new BatchedPart
                {
                    Mesh = mesh,
                    SubMesh = subMesh,
                    Material = materials[i],
                    MeshToRoot = meshToRoot
                });
            }
        }

        private void AddPart(Renderer sourceRenderer, Mesh mesh)
        {
            var partObject = new GameObject(sourceRenderer.name) { layer = m_Layer };
            var partTransform = partObject.transform;
            partTransform.SetParent(Root, false);
            partTransform.SetPositionAndRotation(sourceRenderer.transform.position, sourceRenderer.transform.rotation);
            partTransform.localScale = sourceRenderer is SkinnedMeshRenderer ? Vector3.one : sourceRenderer.transform.lossyScale;

            partObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            ItemInspectionAnimatedCopy.SetupRenderer(partObject.AddComponent<MeshRenderer>(), sourceRenderer);
        }

        private void OnBeginCameraRendering(ScriptableRenderContext context, Camera renderingCamera)
        {
            if (renderingCamera == m_Camera)
            {
                DrawBatchedParts();
            }
        }

        /// <summary>
        /// Части предмета из статического батча: каждый кадр рисуются только камерой осмотра, на слое осмотра,
        /// там, где сейчас корень копии.
        /// </summary>
        private void DrawBatchedParts()
        {
            if (m_BatchedParts.Count == 0 || Root == null || m_Camera == null)
            {
                return;
            }

            Matrix4x4 rootToWorld = Root.localToWorldMatrix;
            // Границы для отсечения и выборки световых проб - вокруг самого предмета, а не всего склеенного меша.
            var worldBounds = new Bounds(Root.position, Vector3.one * (2f * Radius * Root.localScale.x));

            foreach (var part in m_BatchedParts)
            {
                var renderParams = new RenderParams(part.Material)
                {
                    camera = m_Camera,
                    layer = m_Layer,
                    shadowCastingMode = ShadowCastingMode.Off,
                    receiveShadows = false,
                    lightProbeUsage = LightProbeUsage.BlendProbes,
                    reflectionProbeUsage = ReflectionProbeUsage.BlendProbes,
                    worldBounds = worldBounds
                };

                Graphics.RenderMesh(renderParams, part.Mesh, part.SubMesh, rootToWorld * part.MeshToRoot);
            }
        }
    }
}
