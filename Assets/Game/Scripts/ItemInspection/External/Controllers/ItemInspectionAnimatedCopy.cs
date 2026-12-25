using System;
using System.Collections.Generic;
using Game.Scripts.Contracts;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Game.Scripts.ItemInspection.Controllers
{
    /// <summary>
    /// Часть копии предмета, которая двигается при осмотре (<see cref="IItemInspectionAnimationSource"/>): то же дерево
    /// объектов, что у модели, с теми же мешами, материалами и костями и своим Animator - без скриптов, коллайдеров и
    /// частиц. Создаёт и двигает её <see cref="View.ItemInspectionCopy"/>.
    ///
    /// Поза копии - смесь позы, в которой сейчас сама модель на сцене (вес 0), и позы клипа (вес 1). Поэтому при
    /// появлении и при возврате на место копия совпадает с предметом, в какой бы момент его ни застали.
    /// </summary>
    public class ItemInspectionAnimatedCopy : IDisposable
    {
        private readonly IReadOnlyList<Transform> m_SourceNodes;
        private readonly Transform[] m_Nodes;
        private readonly Dictionary<Transform, Transform> m_Copies = new();
        private readonly ModelPose m_RestPose;
        private readonly HashSet<Renderer> m_SourceRenderers = new();
        private readonly float m_EndTime;
        private readonly float m_LoopFrom;

        // Стоит на месте родителя модели, чтобы клип, который двигает и её корень, двигал его относительно того же места.
        private readonly Transform m_Holder;
        private PlayableGraph m_Graph;
        private AnimationClipPlayable m_ClipPlayable;
        private float m_Time;

        /// <summary>
        /// Габариты модели в позе покоя, в мировых координатах, - пока копия стоит на месте предмета.
        /// </summary>
        public Bounds RestBounds { get; private set; }

        /// <summary>
        /// Секунда клипа, на которой сейчас копия.
        /// </summary>
        public float ClipTime => m_Time;

        /// <summary>
        /// null - у предмета нет анимации осмотра или двигать в нём нечего.
        /// </summary>
        public static ItemInspectionAnimatedCopy TryCreate(GameObject source, int layer)
        {
            if (!source.TryGetComponent(out IItemInspectionAnimationSource animation) || animation.InspectionClip == null ||
                animation.ModelAnimator == null || animation.RestPose == null)
            {
                return null;
            }

            var copy = new ItemInspectionAnimatedCopy(animation, layer);

            if (copy.m_SourceRenderers.Count == 0)
            {
                copy.Dispose();
                return null;
            }

            return copy;
        }

        private ItemInspectionAnimatedCopy(IItemInspectionAnimationSource animation, int layer)
        {
            m_RestPose = animation.RestPose;
            m_SourceNodes = m_RestPose.Nodes;
            m_Nodes = new Transform[m_SourceNodes.Count];
            // Чуть раньше конца: ровно в конце клип, импортированный с Loop Time, показал бы первый кадр.
            m_EndTime = Mathf.Max(0f, animation.InspectionClip.length - 0.001f);
            m_LoopFrom = Mathf.Clamp(animation.InspectionLoopFrom, 0f, m_EndTime);
            m_Holder = new GameObject("Animated") { layer = layer }.transform;

            var parent = animation.ModelAnimator.transform.parent;

            if (parent != null)
            {
                m_Holder.SetPositionAndRotation(parent.position, parent.rotation);
                m_Holder.localScale = parent.lossyScale;
            }

            // Габариты - в позе покоя, а появляется копия в той, в какой сейчас сам предмет.
            CopyNodes(layer);
            SetSourcePose(0);
            m_RestPose.Apply(m_Nodes);
            CopyRenderers();

            for (int i = 0; i < m_Nodes.Length; i++)
            {
                SetSourcePose(i);
            }

            CreateGraph(animation.ModelAnimator, animation.InspectionClip);
        }

        /// <summary>
        /// Этот рендерер предмета уже есть в копии.
        /// </summary>
        public bool Contains(Renderer sourceRenderer)
        {
            return m_SourceRenderers.Contains(sourceRenderer);
        }

        /// <summary>
        /// Объект копии, который повторяет объект модели. null - такого в копии нет.
        /// </summary>
        public Transform FindCopy(Transform sourceNode)
        {
            return GetCopy(sourceNode);
        }

        public void AttachTo(Transform root)
        {
            m_Holder.SetParent(root, true);
        }

        /// <summary>
        /// Продвигает клип на deltaTime и ставит копию в позу: weight 0 - как сам предмет, 1 - как в клипе.
        /// </summary>
        public void UpdatePose(float deltaTime, float weight)
        {
            m_Time += deltaTime;

            if (m_Time >= m_EndTime)
            {
                float loopLength = m_EndTime - m_LoopFrom;
                m_Time = loopLength > 0f ? m_LoopFrom + (m_Time - m_EndTime) % loopLength : m_EndTime;
            }

            // Объекты, которых в клипе нет, при осмотре стоят в позе покоя, а корень - там же, где у предмета.
            SetSourcePose(0);
            m_RestPose.Apply(m_Nodes);
            m_ClipPlayable.SetTime(m_Time);
            m_Graph.Evaluate();

            if (weight >= 1f)
            {
                return;
            }

            for (int i = 0; i < m_Nodes.Length; i++)
            {
                var node = m_Nodes[i];
                var sourceNode = m_SourceNodes[i];

                if (node == null || sourceNode == null)
                {
                    continue;
                }

                node.SetLocalPositionAndRotation(
                    Vector3.Lerp(sourceNode.localPosition, node.localPosition, weight),
                    Quaternion.Slerp(sourceNode.localRotation, node.localRotation, weight));
                node.localScale = Vector3.Lerp(sourceNode.localScale, node.localScale, weight);
            }
        }

        public void Dispose()
        {
            if (m_Graph.IsValid())
            {
                m_Graph.Destroy();
            }

            if (m_Holder != null)
            {
                Object.Destroy(m_Holder.gameObject);
            }
        }

        private void CopyNodes(int layer)
        {
            for (int i = 0; i < m_SourceNodes.Count; i++)
            {
                var sourceNode = m_SourceNodes[i];

                // Объект могли удалить или перевесить, после того как запомнили позу покоя.
                if (sourceNode == null)
                {
                    continue;
                }

                var parent = i == 0 ? m_Holder : GetCopy(sourceNode.parent);

                if (parent == null)
                {
                    continue;
                }

                var node = new GameObject(sourceNode.name) { layer = layer }.transform;
                node.SetParent(parent, false);
                node.gameObject.SetActive(sourceNode.gameObject.activeSelf);
                m_Nodes[i] = node;
                m_Copies.Add(sourceNode, node);
            }
        }

        /// <summary>
        /// Видимые меши модели. Зовётся, пока копия стоит в позе покоя: заодно считаются её габариты.
        /// </summary>
        private void CopyRenderers()
        {
            for (int i = 0; i < m_Nodes.Length; i++)
            {
                // Части из статического батча двигаться не могут - их рисует ItemInspectionCopy.
                if (m_Nodes[i] == null || !m_SourceNodes[i].TryGetComponent(out Renderer sourceRenderer) ||
                    !sourceRenderer.enabled || !sourceRenderer.gameObject.activeInHierarchy || sourceRenderer.isPartOfStaticBatch)
                {
                    continue;
                }

                if (sourceRenderer is MeshRenderer && sourceRenderer.TryGetComponent(out MeshFilter meshFilter) &&
                    meshFilter.sharedMesh != null)
                {
                    m_Nodes[i].gameObject.AddComponent<MeshFilter>().sharedMesh = meshFilter.sharedMesh;
                    var meshRenderer = m_Nodes[i].gameObject.AddComponent<MeshRenderer>();
                    SetupRenderer(meshRenderer, sourceRenderer);
                    AddRenderer(sourceRenderer, meshRenderer.bounds);
                }
                else if (sourceRenderer is SkinnedMeshRenderer sourceSkinned && sourceSkinned.sharedMesh != null)
                {
                    var skinned = CopySkinnedRenderer(m_Nodes[i].gameObject, sourceSkinned);
                    AddRenderer(sourceRenderer, GetSkinnedBounds(skinned));
                }
            }
        }

        private SkinnedMeshRenderer CopySkinnedRenderer(GameObject node, SkinnedMeshRenderer source)
        {
            var bones = source.bones;

            for (int i = 0; i < bones.Length; i++)
            {
                bones[i] = GetCopy(bones[i]);
            }

            var skinned = node.AddComponent<SkinnedMeshRenderer>();
            skinned.sharedMesh = source.sharedMesh;
            skinned.bones = bones;
            skinned.rootBone = GetCopy(source.rootBone);
            // Габариты пересчитываются каждый кадр: анимация может далеко уйти от позы покоя, отсекать предмет нельзя.
            skinned.updateWhenOffscreen = true;
            SetupRenderer(skinned, source);

            for (int i = 0; i < source.sharedMesh.blendShapeCount; i++)
            {
                skinned.SetBlendShapeWeight(i, source.GetBlendShapeWeight(i));
            }

            return skinned;
        }

        private Transform GetCopy(Transform sourceNode)
        {
            return sourceNode != null && m_Copies.TryGetValue(sourceNode, out var node) ? node : null;
        }

        private void AddRenderer(Renderer sourceRenderer, Bounds bounds)
        {
            if (m_SourceRenderers.Count == 0)
            {
                RestBounds = bounds;
            }
            else
            {
                var restBounds = RestBounds;
                restBounds.Encapsulate(bounds);
                RestBounds = restBounds;
            }

            m_SourceRenderers.Add(sourceRenderer);
        }

        /// <summary>
        /// Габариты меша с костями в его нынешней позе. SkinnedMeshRenderer.bounds не годится: у импортированной модели
        /// в него уже входит размах всех её анимаций.
        /// </summary>
        private static Bounds GetSkinnedBounds(SkinnedMeshRenderer skinned)
        {
            var mesh = new Mesh();
            skinned.BakeMesh(mesh);
            var bakedToWorld = Matrix4x4.TRS(skinned.transform.position, skinned.transform.rotation, Vector3.one);
            var bounds = GeometryUtility.CalculateBounds(mesh.vertices, bakedToWorld);
            Object.Destroy(mesh);
            return bounds;
        }

        /// <summary>
        /// Материалы предмета и освещение, с которым рисуются все части копии.
        /// </summary>
        public static void SetupRenderer(Renderer copy, Renderer source)
        {
            copy.sharedMaterials = source.sharedMaterials;
            copy.shadowCastingMode = ShadowCastingMode.Off;
            copy.receiveShadows = false;
            copy.lightProbeUsage = LightProbeUsage.BlendProbes;
            copy.reflectionProbeUsage = ReflectionProbeUsage.BlendProbes;
        }

        private void CreateGraph(Animator sourceAnimator, AnimationClip clip)
        {
            var animator = m_Nodes[0].gameObject.AddComponent<Animator>();
            animator.avatar = sourceAnimator.avatar;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            // Время двигает UpdatePose: игра при осмотре на паузе.
            m_Graph = PlayableGraph.Create("ItemInspection");
            m_Graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            m_ClipPlayable = AnimationClipPlayable.Create(m_Graph, clip);
            AnimationPlayableOutput.Create(m_Graph, "Model", animator).SetSourcePlayable(m_ClipPlayable);
            m_Graph.Play();
        }

        private void SetSourcePose(int index)
        {
            var node = m_Nodes[index];
            var sourceNode = m_SourceNodes[index];

            if (node == null || sourceNode == null)
            {
                return;
            }

            node.SetLocalPositionAndRotation(sourceNode.localPosition, sourceNode.localRotation);
            node.localScale = sourceNode.localScale;
        }
    }
}
