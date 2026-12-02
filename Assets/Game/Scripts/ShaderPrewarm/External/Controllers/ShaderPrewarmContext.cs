using System;
using System.Collections.Generic;
using Game.Scripts.ShaderPrewarm.Runtime.Interfaces;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Game.Scripts.ShaderPrewarm.External.Controllers
{
    /// <summary>
    /// Камера прогрева и временные копии эффектов для <see cref="ShaderPrewarmController"/>.
    ///
    /// Камера выключена и рисует только по вызову Render() - в маленькую картинку, которую никто не видит. Настройки -
    /// как у основной камеры игрока (её параметры, рендерер URP, постобработка, сглаживание, тени, HDR и MSAA, формат
    /// картинки - как у промежуточной картинки основной камеры), чтобы драйвер собрал те же состояния конвейера, что
    /// понадобятся игре. Видит камера только слой прогрева - уровня на нём нет, только временные копии эффекта. Стоит
    /// она рядом с эффектом и смотрит на него: в кадр попадает тот же свет, что у игрока, который смотрит туда, - с теми
    /// же ключевыми словами света и теней.
    ///
    /// Копии: MeshRenderer с тем же мешем и материалами там же, где настоящий рендерер (часть статического батча - теми
    /// же сабмешами склеенного меша, с той же лайтмапой); декали; частицы (выключенная
    /// система с включённым родителем ненадолго включается сама, остальные - временной копией). Всё ставится, рисуется
    /// и убирается в одном вызове; сначала копии выключаются - Destroy срабатывает только в конце кадра, а включённую
    /// копию нарисовала бы и основная камера. Копии MeshRenderer и декалей переиспользуются.
    /// </summary>
    public sealed class ShaderPrewarmContext : IShaderPrewarmContext, IDisposable
    {
        // Сколько частиц выпускает каждая система на один показ.
        private const int ParticlesPerSystem = 8;
        // Частицы, выпущенные в этом же кадре, рисуются, только когда система посчитала их границы: для этого она
        // проживает чуть-чуть времени.
        private const float ParticleSimulateSeconds = 0.02f;
        private const float MinRadius = 0.25f;
        private const float MinDecalSize = 0.5f;

        private readonly int m_Layer;
        private readonly int m_TextureSize;
        private readonly GameObject m_Root;
        // Выключен: копии частиц создаются в нём, чтобы ничего в них не проснулось раньше времени.
        private readonly Transform m_CopyHolder;
        private readonly Camera m_Camera;
        private readonly List<MeshRenderer> m_Meshes = new();
        private readonly List<DecalProjector> m_Decals = new();
        private readonly List<ParticleSystem> m_EmitSystems = new();
        private readonly List<GameObject> m_InPlaceParticles = new();
        private readonly List<GameObject> m_ParticleCopies = new();
        private readonly List<(GameObject gameObject, int layer)> m_SavedLayers = new();
        private readonly List<Transform> m_TransformBuffer = new();
        private readonly List<Component> m_ComponentBuffer = new();
        private readonly List<ParticleSystem> m_ParticleBuffer = new();

        private RenderTexture m_Texture;
        private Bounds m_Bounds;
        private int m_UsedMeshes;
        private int m_UsedDecals;
        private int m_Skipped;

        /// <summary>
        /// Картинка камеры прогрева (после показа в ней остаётся последний кадр - для проверки).
        /// </summary>
        public RenderTexture Texture => m_Texture;

        /// <summary>
        /// Сколько раз камера прогрева рисовала (показ, где нечего было поставить, не рисует).
        /// </summary>
        public int RenderCount { get; private set; }

        public ShaderPrewarmContext(Scene scene, int layer, int textureSize)
        {
            m_Layer = layer;
            m_TextureSize = textureSize;

            m_Root = new GameObject("ShaderPrewarmStage") { layer = layer };
            // Корень - в мировом нуле: у копий локальное положение совпадает с мировым.
            if (scene.IsValid() && scene.isLoaded)
            {
                SceneManager.MoveGameObjectToScene(m_Root, scene);
            }

            var holder = new GameObject("Copies") { layer = layer };
            holder.SetActive(false);
            m_CopyHolder = holder.transform;
            m_CopyHolder.SetParent(m_Root.transform, false);

            var cameraObject = new GameObject("Camera");
            cameraObject.transform.SetParent(m_Root.transform, false);
            m_Camera = cameraObject.AddComponent<Camera>();
            m_Camera.enabled = false;
        }

        /// <summary>
        /// Начать показ: камера берёт настройки основной камеры и встаёт так, чтобы видеть эти границы.
        /// </summary>
        public void Begin(Bounds bounds, Camera main)
        {
            Release();
            m_Bounds = bounds;
            SetupCamera(main);
            PlaceCamera(main.transform.position);
        }

        /// <summary>
        /// Закончить показ: всё, что источник поставил и не нарисовал (например, упал с ошибкой), убирается.
        /// </summary>
        public void End()
        {
            Release();
        }

        /// <summary>
        /// Сколько частей эффекта пропущено с прошлого вызова.
        /// </summary>
        public int TakeSkipped()
        {
            int skipped = m_Skipped;
            m_Skipped = 0;
            return skipped;
        }

        public void AddMesh(Renderer source, Mesh mesh, Material[] materials)
        {
            if (source == null || mesh == null || materials == null || materials.Length == 0)
            {
                return;
            }

            if (source is MeshRenderer batched && batched.isPartOfStaticBatch && batched.subMeshStartIndex > 0)
            {
                // Часть статического батча - лишь диапазон сабмешей склеенного меша: материалы встают на её сабмеши,
                // пустые места перед ними не рисуются.
                var slots = new Material[batched.subMeshStartIndex + materials.Length];
                Array.Copy(materials, 0, slots, batched.subMeshStartIndex, materials.Length);
                materials = slots;
            }

            MeshRenderer copy = TakeMesh();
            copy.GetComponent<MeshFilter>().sharedMesh = mesh;
            copy.sharedMaterials = materials;
            // То, от чего зависят варианты шейдера и проходы: тени, пробы, лайтмапа.
            copy.shadowCastingMode = source.shadowCastingMode;
            copy.receiveShadows = source.receiveShadows;
            copy.staticShadowCaster = source.staticShadowCaster;
            copy.lightProbeUsage = source.lightProbeUsage;
            copy.reflectionProbeUsage = source.reflectionProbeUsage;
            copy.probeAnchor = source.probeAnchor;
            copy.lightmapIndex = source.lightmapIndex;
            copy.lightmapScaleOffset = source.lightmapScaleOffset;
            copy.renderingLayerMask = source.renderingLayerMask;
            copy.motionVectorGenerationMode = source.motionVectorGenerationMode;

            Transform copyTransform = copy.transform;

            if (source.isPartOfStaticBatch)
            {
                // Склеенный меш статического батча - в мировых координатах (батчи с корнем из кода в проекте не
                // используются).
                copyTransform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                copyTransform.localScale = Vector3.one;
            }
            else
            {
                Transform sourceTransform = source.transform;
                copyTransform.SetPositionAndRotation(sourceTransform.position, sourceTransform.rotation);
                copyTransform.localScale = sourceTransform.lossyScale;
            }

            copy.gameObject.SetActive(true);
        }

        public void AddParticles(ParticleSystem particles)
        {
            if (particles == null)
            {
                return;
            }

            GameObject source = particles.gameObject;

            // Скрипты и звуки в системе частиц проснулись бы при включении - такую не показываем.
            if (!HasOnlyParticles(source))
            {
                m_Skipped++;
                return;
            }

            Transform parent = source.transform.parent;
            GameObject shown;

            if (!source.activeSelf && (parent == null || parent.gameObject.activeInHierarchy))
            {
                // Выключенная система с включённым родителем (заготовка пузырей плавления): на один показ включается
                // сама, на слое прогрева, потом выключается, слои возвращаются.
                SaveLayers(source);
                SetLayer(source);
                m_InPlaceParticles.Add(source);
                shown = source;
            }
            else
            {
                // Система внутри выключенного объекта (нарост гнезда) или уже включённая - временная копия: включать
                // сам объект нельзя (проснулись бы его соседи), а включённую систему видит игрок.
                shown = Object.Instantiate(source, m_CopyHolder, false);
                shown.SetActive(false);
                SetLayer(shown);

                Transform copyTransform = shown.transform;
                Transform sourceTransform = source.transform;
                copyTransform.SetParent(m_Root.transform, false);
                copyTransform.SetPositionAndRotation(sourceTransform.position, sourceTransform.rotation);
                copyTransform.localScale = sourceTransform.lossyScale;
                m_ParticleCopies.Add(shown);
            }

            shown.SetActive(true);
            shown.GetComponentsInChildren(true, m_ParticleBuffer);
            m_EmitSystems.AddRange(m_ParticleBuffer);
            m_ParticleBuffer.Clear();
        }

        public void AddDecal(Material material)
        {
            if (material == null)
            {
                return;
            }

            DecalProjector decal = TakeDecal();
            decal.material = material;
            decal.pivot = Vector3.zero;
            decal.size = Vector3.one * Mathf.Max(m_Bounds.size.magnitude, MinDecalSize);
            // Перед камерой, посреди эффекта, проецируется туда же, куда смотрит камера.
            decal.transform.SetPositionAndRotation(m_Bounds.center, m_Camera.transform.rotation);
            decal.gameObject.SetActive(true);
        }

        public void AddSkipped(int count)
        {
            m_Skipped += Mathf.Max(0, count);
        }

        public void Render()
        {
            if (m_UsedMeshes == 0 && m_UsedDecals == 0 && m_EmitSystems.Count == 0)
            {
                Release();
                return;
            }

            foreach (ParticleSystem system in m_EmitSystems)
            {
                system.Emit(ParticlesPerSystem);
            }

            foreach (ParticleSystem system in m_EmitSystems)
            {
                system.Simulate(ParticleSimulateSeconds, false, false, false);
            }

            m_Camera.Render();
            RenderCount++;
            Release();
        }

        public void Dispose()
        {
            Release();

            if (m_Root != null)
            {
                Object.Destroy(m_Root);
            }

            if (m_Texture != null)
            {
                m_Texture.Release();
                Object.Destroy(m_Texture);
                m_Texture = null;
            }
        }

        /// <summary>
        /// Убрать всё поставленное: сначала выключить (Destroy - только в конце кадра), вернуть слои, убрать частицы.
        /// </summary>
        private void Release()
        {
            for (int i = 0; i < m_UsedMeshes; i++)
            {
                MeshRenderer copy = m_Meshes[i];
                copy.gameObject.SetActive(false);
                copy.GetComponent<MeshFilter>().sharedMesh = null;
                copy.sharedMaterials = Array.Empty<Material>();
            }

            for (int i = 0; i < m_UsedDecals; i++)
            {
                m_Decals[i].gameObject.SetActive(false);
                m_Decals[i].material = null;
            }

            foreach (ParticleSystem system in m_EmitSystems)
            {
                if (system != null)
                {
                    system.Clear(false);
                }
            }

            foreach (GameObject inPlace in m_InPlaceParticles)
            {
                if (inPlace != null)
                {
                    inPlace.SetActive(false);
                }
            }

            foreach (GameObject copy in m_ParticleCopies)
            {
                if (copy != null)
                {
                    copy.SetActive(false);
                    Object.Destroy(copy);
                }
            }

            foreach (var saved in m_SavedLayers)
            {
                if (saved.gameObject != null)
                {
                    saved.gameObject.layer = saved.layer;
                }
            }

            m_UsedMeshes = 0;
            m_UsedDecals = 0;
            m_EmitSystems.Clear();
            m_InPlaceParticles.Clear();
            m_ParticleCopies.Clear();
            m_SavedLayers.Clear();
        }

        private void SetupCamera(Camera main)
        {
            m_Camera.CopyFrom(main);
            m_Camera.enabled = false;
            m_Camera.rect = new Rect(0f, 0f, 1f, 1f);
            m_Camera.clearFlags = CameraClearFlags.SolidColor;
            m_Camera.backgroundColor = Color.black;
            m_Camera.cullingMask = 1 << m_Layer;
            // Копии - динамические объекты: окклюзия уровня могла бы их отсечь.
            m_Camera.useOcclusionCulling = false;
            m_Camera.targetTexture = GetTexture(main);
            m_Camera.ResetAspect();

            UniversalAdditionalCameraData mainData = main.GetUniversalAdditionalCameraData();
            UniversalAdditionalCameraData data = m_Camera.GetUniversalAdditionalCameraData();
            data.renderType = CameraRenderType.Base;
            data.SetRenderer(FindRendererIndex(mainData));
            data.renderPostProcessing = mainData.renderPostProcessing;
            data.antialiasing = mainData.antialiasing;
            data.antialiasingQuality = mainData.antialiasingQuality;
            data.requiresDepthOption = mainData.requiresDepthOption;
            data.requiresColorOption = mainData.requiresColorOption;
            data.renderShadows = mainData.renderShadows;
            data.stopNaN = mainData.stopNaN;
            data.dithering = mainData.dithering;
            data.volumeLayerMask = mainData.volumeLayerMask;
            data.volumeTrigger = null;
            data.allowXRRendering = false;
            m_Camera.SetVolumeFrameworkUpdateMode(main.GetVolumeFrameworkUpdateMode());
        }

        // Со стороны игрока, на таком расстоянии, чтобы границы эффекта целиком были в кадре. Стены между ними камера
        // прогрева не видит.
        private void PlaceCamera(Vector3 viewerPosition)
        {
            Vector3 center = m_Bounds.center;
            float radius = Mathf.Max(m_Bounds.extents.magnitude, MinRadius);
            float halfFov = Mathf.Clamp(m_Camera.fieldOfView, 10f, 120f) * 0.5f * Mathf.Deg2Rad;
            float distance = radius / Mathf.Sin(halfFov) + m_Camera.nearClipPlane;
            Vector3 toViewer = viewerPosition - center;

            if (toViewer.sqrMagnitude < 0.0001f)
            {
                toViewer = Vector3.back;
            }

            Vector3 position = center + toViewer.normalized * distance;
            m_Camera.transform.SetPositionAndRotation(position, Quaternion.LookRotation(center - position));
        }

        private RenderTexture GetTexture(Camera main)
        {
            var asset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            bool isHdr = main.allowHDR && asset != null && asset.supportsHDR;
            GraphicsFormat colorFormat = isHdr
                ? GetHdrFormat(asset.hdrColorBufferPrecision)
                : SystemInfo.GetGraphicsFormat(DefaultFormat.LDR);
            int msaaSamples = main.allowMSAA && asset != null && asset.msaaSampleCount > 1 ? asset.msaaSampleCount : 1;

            if (m_Texture != null && m_Texture.IsCreated() && m_Texture.graphicsFormat == colorFormat
                && m_Texture.antiAliasing == msaaSamples)
            {
                return m_Texture;
            }

            if (m_Texture != null)
            {
                m_Texture.Release();
                Object.Destroy(m_Texture);
            }

            var descriptor = new RenderTextureDescriptor(m_TextureSize, m_TextureSize, colorFormat,
                SystemInfo.GetGraphicsFormat(DefaultFormat.DepthStencil))
            {
                msaaSamples = msaaSamples
            };

            m_Texture = new RenderTexture(descriptor) { name = "ShaderPrewarm" };
            m_Texture.Create();
            return m_Texture;
        }

        // Как формат промежуточной картинки камеры в URP (UniversalRenderPipeline.MakeRenderTextureGraphicsFormat):
        // камера, у которой есть своя картинка, рисует прямо в формате этой картинки, а состояния конвейера зависят
        // от формата.
        private static GraphicsFormat GetHdrFormat(HDRColorBufferPrecision precision)
        {
            if (!Graphics.preserveFramebufferAlpha && precision != HDRColorBufferPrecision._64Bits
                && SystemInfo.IsFormatSupported(GraphicsFormat.B10G11R11_UFloatPack32, GraphicsFormatUsage.Blend))
            {
                return GraphicsFormat.B10G11R11_UFloatPack32;
            }

            if (SystemInfo.IsFormatSupported(GraphicsFormat.R16G16B16A16_SFloat, GraphicsFormatUsage.Blend))
            {
                return GraphicsFormat.R16G16B16A16_SFloat;
            }

            return SystemInfo.GetGraphicsFormat(DefaultFormat.HDR);
        }

        private static int FindRendererIndex(UniversalAdditionalCameraData mainData)
        {
            var asset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;

            if (asset == null)
            {
                return -1;
            }

            ScriptableRenderer renderer = mainData.scriptableRenderer;

            for (int i = 0; i < asset.rendererDataList.Length; i++)
            {
                if (asset.GetRenderer(i) == renderer)
                {
                    return i;
                }
            }

            return -1;
        }

        private MeshRenderer TakeMesh()
        {
            if (m_UsedMeshes == m_Meshes.Count)
            {
                var copy = new GameObject("Mesh") { layer = m_Layer };
                copy.SetActive(false);
                copy.transform.SetParent(m_Root.transform, false);
                copy.AddComponent<MeshFilter>();
                var meshRenderer = copy.AddComponent<MeshRenderer>();
                meshRenderer.allowOcclusionWhenDynamic = false;
                m_Meshes.Add(meshRenderer);
            }

            return m_Meshes[m_UsedMeshes++];
        }

        private DecalProjector TakeDecal()
        {
            if (m_UsedDecals == m_Decals.Count)
            {
                var copy = new GameObject("Decal") { layer = m_Layer };
                copy.SetActive(false);
                copy.transform.SetParent(m_Root.transform, false);
                m_Decals.Add(copy.AddComponent<DecalProjector>());
            }

            return m_Decals[m_UsedDecals++];
        }

        private bool HasOnlyParticles(GameObject source)
        {
            source.GetComponentsInChildren(true, m_ComponentBuffer);
            bool isOnlyParticles = true;

            foreach (Component component in m_ComponentBuffer)
            {
                if (component is not Transform && component is not ParticleSystem && component is not ParticleSystemRenderer)
                {
                    isOnlyParticles = false;
                    break;
                }
            }

            m_ComponentBuffer.Clear();
            return isOnlyParticles;
        }

        private void SaveLayers(GameObject root)
        {
            root.GetComponentsInChildren(true, m_TransformBuffer);

            foreach (Transform child in m_TransformBuffer)
            {
                m_SavedLayers.Add((child.gameObject, child.gameObject.layer));
            }

            m_TransformBuffer.Clear();
        }

        private void SetLayer(GameObject root)
        {
            root.GetComponentsInChildren(true, m_TransformBuffer);

            foreach (Transform child in m_TransformBuffer)
            {
                child.gameObject.layer = m_Layer;
            }

            m_TransformBuffer.Clear();
        }
    }
}
