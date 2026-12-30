using System.Collections.Generic;
using Unity.Collections;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.Scripts.SpaceWarp.EditorTools
{
    /// <summary>
    /// Раздробленные копии сеток в одном файле. Исходные сетки не меняются; одинаковые предметы одного масштаба получают общую копию,
    /// а сетка, где все рёбра и так короткие, остаётся исходной.
    /// </summary>
    public sealed class SubdividedMeshes
    {
        private readonly string m_AssetPath;
        private readonly float m_MaxEdge;
        private readonly Dictionary<(Mesh, Vector3), Mesh> m_Copies = new();
        private Mesh m_Main;

        public int VertexCount { get; private set; }
        public int MeshCount { get; private set; }

        /// <summary>Файл, который лежал по этому пути, удаляется: сетки в нём делаются заново.</summary>
        public SubdividedMeshes(string assetPath, float maxEdge)
        {
            m_AssetPath = assetPath;
            m_MaxEdge = maxEdge;
            AssetDatabase.DeleteAsset(assetPath);
        }

        /// <summary>Подменить сетки у всех MeshFilter под корнем.</summary>
        public void Replace(GameObject root)
        {
            foreach (var filter in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filter.sharedMesh != null)
                {
                    filter.sharedMesh = Get(filter.sharedMesh, filter.transform.lossyScale);
                }
            }
        }

        /// <summary>Раздробить готовую поверхность и сохранить её сеткой.</summary>
        public Mesh Add(string name, MeshSurface surface)
        {
            MeshSubdivision.Split(surface, Vector3.one, m_MaxEdge);

            return Save(name, surface);
        }

        /// <summary>Записать файл сеток на диск, не трогая остальные несохранённые ассеты проекта.</summary>
        public void SaveAsset()
        {
            if (m_Main != null)
            {
                EditorUtility.SetDirty(m_Main);
                AssetDatabase.SaveAssetIfDirty(m_Main);
            }
        }

        private Mesh Get(Mesh source, Vector3 scale)
        {
            if (m_Copies.TryGetValue((source, scale), out var copy))
            {
                return copy;
            }

            var surface = Read(source);
            copy = surface != null && MeshSubdivision.Split(surface, scale, m_MaxEdge) ? Save(source.name, surface) : source;
            m_Copies.Add((source, scale), copy);

            return copy;
        }

        private static MeshSurface Read(Mesh source)
        {
            // Mesh.vertices у моделей без Read/Write недоступны, эта выборка редактора читает любые.
            using var array = MeshUtility.AcquireReadOnlyMeshData(source);
            var data = array[0];
            var surface = new MeshSurface();
            int count = data.vertexCount;

            for (int i = 0; i < data.subMeshCount; i++)
            {
                var submesh = data.GetSubMesh(i);

                if (submesh.topology != MeshTopology.Triangles)
                {
                    Debug.LogWarning($"[SpaceWarp] Сетка {source.name} не из треугольников, не дробится.", source);

                    return null;
                }

                using var indices = new NativeArray<int>(submesh.indexCount, Allocator.Temp);
                data.GetIndices(indices, i);
                surface.Submeshes.Add(new List<int>(indices));
            }

            using (var positions = new NativeArray<Vector3>(count, Allocator.Temp))
            {
                data.GetVertices(positions);
                surface.Positions.AddRange(positions);
            }

            if (data.HasVertexAttribute(VertexAttribute.Normal))
            {
                using var normals = new NativeArray<Vector3>(count, Allocator.Temp);
                data.GetNormals(normals);
                surface.Normals.AddRange(normals);
            }

            if (data.HasVertexAttribute(VertexAttribute.Tangent))
            {
                using var tangents = new NativeArray<Vector4>(count, Allocator.Temp);
                data.GetTangents(tangents);
                surface.Tangents.AddRange(tangents);
            }

            if (data.HasVertexAttribute(VertexAttribute.Color))
            {
                using var colors = new NativeArray<Color>(count, Allocator.Temp);
                data.GetColors(colors);
                surface.Colors.AddRange(colors);
            }

            for (int i = 0; i < MeshSurface.UvChannelCount; i++)
            {
                if (data.HasVertexAttribute(VertexAttribute.TexCoord0 + i))
                {
                    using var uv = new NativeArray<Vector2>(count, Allocator.Temp);
                    data.GetUVs(i, uv);
                    surface.Uvs[i].AddRange(uv);
                }
            }

            return surface;
        }

        private Mesh Save(string name, MeshSurface surface)
        {
            var mesh = new Mesh
            {
                name = name,
                indexFormat = surface.Positions.Count > ushort.MaxValue ? IndexFormat.UInt32 : IndexFormat.UInt16
            };

            mesh.SetVertices(surface.Positions);

            if (surface.Normals.Count > 0)
            {
                mesh.SetNormals(surface.Normals);
            }

            if (surface.Tangents.Count > 0)
            {
                mesh.SetTangents(surface.Tangents);
            }

            if (surface.Colors.Count > 0)
            {
                mesh.SetColors(surface.Colors);
            }

            for (int i = 0; i < MeshSurface.UvChannelCount; i++)
            {
                if (surface.Uvs[i].Count > 0)
                {
                    mesh.SetUVs(i, surface.Uvs[i]);
                }
            }

            mesh.subMeshCount = surface.Submeshes.Count;

            for (int i = 0; i < surface.Submeshes.Count; i++)
            {
                mesh.SetTriangles(surface.Submeshes[i], i, false);
            }

            mesh.RecalculateBounds();

            if (m_Main != null)
            {
                AssetDatabase.AddObjectToAsset(mesh, m_AssetPath);
            }
            else
            {
                AssetDatabase.CreateAsset(mesh, m_AssetPath);
                m_Main = mesh;
            }

            MeshCount++;
            VertexCount += surface.Positions.Count;

            return mesh;
        }
    }
}
