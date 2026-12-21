using JuicyDI;
using JuicyDI.Attributes;
using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.HoleFace.View
{
    /// <summary>
    /// Бездна в голове HoleFace: шейдеру дыры (Custom/HoleFace/Void_Abyss2) каждый кадр передаётся, где дыра в мире -
    /// центр входа, ось наружу, верх и радиусы. Дыра целиком на кости головы, поэтому всё считается от неё так же, как
    /// скиннинг: кость × bindpose. Где дыра на модели, задано в осях Blender (из экспорта аниматора); как оси Blender
    /// легли в сетку после импорта, определяется при старте: из 48 соответствий осей берётся то, что ставит центр дыры
    /// ближе всего к центру вершин её подсетки (масштаб - по размеру подсетки). Центр и масштаб меряются по сетке в
    /// редакторе (меню компонента «Измерить дыру по сетке») и хранятся в компоненте: в сборке сетке не нужен Read/Write.
    /// Считается в LateUpdate - после аниматора, иначе дыра отставала бы от головы на кадр.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(400)]
    public class HoleFaceVoidView : MonoBehaviour, ISequence
    {
        private static readonly int s_CenterId = Shader.PropertyToID("_HoleCenterWS");
        private static readonly int s_AxisId = Shader.PropertyToID("_HoleAxisWS");
        private static readonly int s_UpId = Shader.PropertyToID("_HoleUpWS");
        private static readonly int s_RadiusId = Shader.PropertyToID("_HoleRadius");

        // Дыра на модели в покое (Blender, метры): центр входа, ось наружу, верх, центр и размер её граней.
        private static readonly Vector3 s_BlenderCenter = new(0.0973f, -0.4400f, 1.6821f);
        private static readonly Vector3 s_BlenderAxis = new(0.0232f, -0.9282f, -0.3713f);
        private static readonly Vector3 s_BlenderUp = new(0.0093f, -0.3712f, 0.9285f);
        private static readonly Vector3 s_BlenderVoidCentre = new(0.0998f, -0.4163f, 1.6697f);
        private static readonly Vector3 s_BlenderVoidSize = new(0.2381f, 0.2021f, 0.3151f);

        [Tooltip("Сетка HoleFace с подсеткой дыры. Пусто - первая SkinnedMeshRenderer в детях.")]
        [SerializeField] private SkinnedMeshRenderer m_Renderer;
        [Tooltip("Кость головы, на которой дыра.")]
        [SerializeField] private string m_HeadBoneName = "Head";
        [Tooltip("Начало имени материала дыры: его подсетке передаётся положение дыры.")]
        [SerializeField] private string m_VoidMaterialName = "HoleFace_Void";
        [Tooltip("Полуширина дыры поперёк, м (в Blender, при масштабе 1).")]
        [SerializeField, Min(0f)] private float m_RadiusAcross = 0.100f;
        [Tooltip("Полувысота дыры вдоль верха, м (в Blender, при масштабе 1).")]
        [SerializeField, Min(0f)] private float m_RadiusUp = 0.115f;

        [Header("Измерено по сетке")]
        [Tooltip("Центр вершин подсетки дыры в пространстве сетки. Заполняет меню компонента «Измерить дыру по сетке».")]
        [SerializeField] private Vector3 m_VoidCentreInMesh;
        [Tooltip("Масштаб сетки относительно Blender (по размеру подсетки дыры). 0 - не измерено: дыра не настраивается. " +
                 "Заполняет меню компонента «Измерить дыру по сетке».")]
        [SerializeField, Min(0f)] private float m_MeshScale;

        private MaterialPropertyBlock m_Block;
        private Transform m_Head;
        private Matrix4x4 m_Bind;
        private Vector3 m_Center;
        private Vector3 m_Axis;
        private Vector3 m_Up;
        private Vector3 m_Side;
        private float m_RadiusX;
        private float m_RadiusY;
        private int m_Submesh = -1;

        public void MethodInit()
        {
            if (m_Renderer == null)
            {
                m_Renderer = GetComponentInChildren<SkinnedMeshRenderer>(true);
            }

            m_Block = new MaterialPropertyBlock();
            m_Submesh = -1;
            m_Head = null;

            if (m_Renderer == null || m_Renderer.sharedMesh == null)
            {
                Debug.LogWarning("[NPC] HoleFaceVoidView: нет сетки.", this);
                return;
            }

            var materials = m_Renderer.sharedMaterials;

            for (int i = 0; i < materials.Length; i++)
            {
                if (materials[i] != null && materials[i].name.StartsWith(m_VoidMaterialName))
                {
                    m_Submesh = i;
                }
            }

            var bones = m_Renderer.bones;
            int head = -1;

            for (int i = 0; i < bones.Length; i++)
            {
                if (bones[i] != null && bones[i].name == m_HeadBoneName)
                {
                    head = i;
                }
            }

            if (m_Submesh < 0 || head < 0)
            {
                Debug.LogWarning($"[NPC] HoleFaceVoidView: нет подсетки '{m_VoidMaterialName}' или кости '{m_HeadBoneName}'.", this);
                m_Submesh = -1;
                return;
            }

            if (m_MeshScale <= 0f)
            {
                Debug.LogWarning("[NPC] HoleFaceVoidView: дыра не измерена - меню компонента «Измерить дыру по сетке».", this);
                m_Submesh = -1;
                return;
            }

            m_Head = bones[head];
            m_Bind = m_Renderer.sharedMesh.bindposes[head];
            float scale = m_MeshScale;
            var map = PickAxisMap(m_VoidCentreInMesh, scale, out float error);

            if (error > 0.02f * scale)
            {
                Debug.LogWarning($"[NPC] HoleFaceVoidView: место дыры не сходится на {error / scale:0.000} м.", this);
            }

            m_Center = map.MultiplyVector(s_BlenderCenter) * scale;
            m_Axis = map.MultiplyVector(s_BlenderAxis).normalized;
            m_Up = map.MultiplyVector(s_BlenderUp).normalized;
            m_Side = Vector3.Cross(m_Up, m_Axis).normalized;
            m_RadiusX = m_RadiusAcross * scale;
            m_RadiusY = m_RadiusUp * scale;
        }

        public void MethodStart()
        {
        }

        private void LateUpdate()
        {
            if (m_Head == null || m_Submesh < 0)
            {
                return;
            }

            // Из пространства сетки в мир через кость головы - как скиннинг: кость × bindpose.
            Matrix4x4 toWorld = m_Head.localToWorldMatrix * m_Bind;

            m_Renderer.GetPropertyBlock(m_Block, m_Submesh);
            m_Block.SetVector(s_CenterId, toWorld.MultiplyPoint3x4(m_Center));
            m_Block.SetVector(s_AxisId, toWorld.MultiplyVector(m_Axis).normalized);
            m_Block.SetVector(s_UpId, toWorld.MultiplyVector(m_Up).normalized);
            m_Block.SetVector(s_RadiusId, new Vector4(toWorld.MultiplyVector(m_Side * m_RadiusX).magnitude,
                toWorld.MultiplyVector(m_Up * m_RadiusY).magnitude, 0f, 0f));
            m_Renderer.SetPropertyBlock(m_Block, m_Submesh);
        }

        // Центр вершин подсетки дыры (каждая вершина один раз) и масштаб сетки относительно Blender - в поля компонента.
        [ContextMenu("Измерить дыру по сетке")]
        private void MeasureVoid()
        {
            var renderer = m_Renderer != null ? m_Renderer : GetComponentInChildren<SkinnedMeshRenderer>(true);
            var mesh = renderer != null ? renderer.sharedMesh : null;

            if (mesh == null)
            {
                Debug.LogWarning("[NPC] HoleFaceVoidView: нет сетки.", this);
                return;
            }

            var materials = renderer.sharedMaterials;
            int submesh = -1;

            for (int i = 0; i < materials.Length; i++)
            {
                if (materials[i] != null && materials[i].name.StartsWith(m_VoidMaterialName))
                {
                    submesh = i;
                }
            }

            if (submesh < 0)
            {
                Debug.LogWarning($"[NPC] HoleFaceVoidView: нет подсетки '{m_VoidMaterialName}'.", this);
                return;
            }

            var vertices = mesh.vertices;
            var used = new System.Collections.Generic.HashSet<int>(mesh.GetTriangles(submesh));
            Vector3 sum = Vector3.zero;
            Vector3 min = Vector3.positiveInfinity;
            Vector3 max = Vector3.negativeInfinity;

            foreach (int index in used)
            {
                sum += vertices[index];
                min = Vector3.Min(min, vertices[index]);
                max = Vector3.Max(max, vertices[index]);
            }

            m_VoidCentreInMesh = sum / Mathf.Max(1, used.Count);
            m_MeshScale = used.Count > 0 ? (max - min).magnitude / s_BlenderVoidSize.magnitude : 0f;
#if UNITY_EDITOR
            UnityEditor.EditorUtility.SetDirty(this);
#endif
        }

        // Перестановка осей со знаками (Blender -> сетка), при которой центр дыры ближе всего к центру её вершин.
        private static Matrix4x4 PickAxisMap(Vector3 centre, float scale, out float bestError)
        {
            int[][] permutations =
            {
                new[] { 0, 1, 2 }, new[] { 0, 2, 1 }, new[] { 1, 0, 2 }, new[] { 1, 2, 0 }, new[] { 2, 0, 1 }, new[] { 2, 1, 0 }
            };
            Matrix4x4 best = Matrix4x4.identity;
            bestError = float.MaxValue;

            foreach (var permutation in permutations)
            {
                for (int signs = 0; signs < 8; signs++)
                {
                    var map = Matrix4x4.zero;

                    for (int row = 0; row < 3; row++)
                    {
                        map[row, permutation[row]] = ((signs >> row) & 1) == 0 ? 1f : -1f;
                    }

                    map[3, 3] = 1f;
                    float error = (map.MultiplyVector(s_BlenderVoidCentre) * scale - centre).magnitude;

                    if (error < bestError)
                    {
                        bestError = error;
                        best = map;
                    }
                }
            }

            return best;
        }
    }
}
