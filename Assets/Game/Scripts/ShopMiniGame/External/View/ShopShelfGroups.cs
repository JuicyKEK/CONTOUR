using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.Scripts.ShopMiniGame.View
{
    /// <summary>
    /// Объединяет только неподвижный декор соседних полок при запуске.
    /// В сцене каждую банку и бутылку по-прежнему можно редактировать отдельно.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ShopShelfGroups : MonoBehaviour
    {
        private const float CellSize = 2.5f;
        private readonly List<MeshRenderer> m_Originals = new();
        private readonly List<Mesh> m_Meshes = new();
        private GameObject m_Display;

        private void Start()
        {
            Transform shop = transform.parent;
            if (shop == null) return;

            var groups = new Dictionary<(int, int, Material), List<CombineInstance>>();
            Collect(shop.Find("Cans"), "Can_", groups);
            Collect(shop.Find("Bottles"), "Bottle_", groups);
            if (groups.Count == 0) return;

            m_Display = new GameObject("Shelf stock");
            m_Display.transform.SetParent(transform, false);
            m_Display.SetActive(false);
            foreach (var entry in groups)
            {
                var mesh = new Mesh { name = "Shelf stock" };
                m_Meshes.Add(mesh);
                mesh.CombineMeshes(entry.Value.ToArray(), true, true);
                mesh.UploadMeshData(true);

                var item = new GameObject(entry.Key.Item3.name);
                item.transform.SetParent(m_Display.transform, false);
                item.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = item.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = entry.Key.Item3;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.motionVectorGenerationMode = MotionVectorGenerationMode.Camera;
            }
            ShowCombined(true);
        }

        private void Collect(Transform shelf, string prefix,
            Dictionary<(int, int, Material), List<CombineInstance>> groups)
        {
            if (shelf == null) return;

            foreach (Transform item in shelf)
            {
                if (!item.gameObject.activeInHierarchy || item.gameObject.layer != 0 ||
                    !item.TryGetComponent(out MeshFilter filter) ||
                    !item.TryGetComponent(out MeshRenderer renderer) ||
                    !renderer.enabled || renderer.forceRenderingOff || renderer.isPartOfStaticBatch ||
                    renderer.shadowCastingMode != ShadowCastingMode.Off || renderer.HasPropertyBlock())
                    continue;

                Mesh mesh = filter.sharedMesh;
                if (!mesh || !mesh.isReadable || !mesh.name.StartsWith(prefix, System.StringComparison.Ordinal))
                    continue;

                var materials = renderer.sharedMaterials;
                if (materials.Length != mesh.subMeshCount || System.Array.Exists(materials, m => !m || m.renderQueue > 2500))
                    continue;

                Matrix4x4 local = transform.worldToLocalMatrix * item.localToWorldMatrix;
                if (local.determinant <= 0) continue;
                int x = Mathf.FloorToInt(local.m03 / CellSize);
                int z = Mathf.FloorToInt(local.m23 / CellSize);

                for (int i = 0; i < materials.Length; i++)
                {
                    var key = (x, z, materials[i]);
                    if (!groups.TryGetValue(key, out var pieces))
                        groups.Add(key, pieces = new List<CombineInstance>());

                    pieces.Add(new CombineInstance { mesh = mesh, subMeshIndex = i, transform = local });
                }
                m_Originals.Add(renderer);
            }
        }

        private void ShowCombined(bool show)
        {
            if (!m_Display) return;
            m_Display.SetActive(show);
            foreach (var original in m_Originals)
                if (original) original.forceRenderingOff = show;
        }

        private void OnEnable() => ShowCombined(true);
        private void OnDisable() => ShowCombined(false);

        private void OnDestroy()
        {
            if (m_Display) Destroy(m_Display);
            foreach (var mesh in m_Meshes) Destroy(mesh);
        }
    }
}
