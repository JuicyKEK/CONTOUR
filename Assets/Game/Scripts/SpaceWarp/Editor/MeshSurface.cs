using System.Collections.Generic;
using UnityEngine;

namespace Game.Scripts.SpaceWarp.EditorTools
{
    /// <summary>Сетка списками: её можно резать и проверять без обращения к движку. Чего у вершин нет, тот список пуст.</summary>
    public sealed class MeshSurface
    {
        public const int UvChannelCount = 4;

        public readonly List<Vector3> Positions = new();
        public readonly List<Vector3> Normals = new();
        public readonly List<Vector4> Tangents = new();
        public readonly List<Color> Colors = new();
        public readonly List<Vector2>[] Uvs = new List<Vector2>[UvChannelCount];
        public readonly List<List<int>> Submeshes = new();

        public MeshSurface()
        {
            for (int i = 0; i < UvChannelCount; i++)
            {
                Uvs[i] = new List<Vector2>();
            }
        }

        /// <summary>Добавить вершину посередине между двумя.</summary>
        public int AddMiddle(int a, int b)
        {
            Positions.Add((Positions[a] + Positions[b]) * 0.5f);

            if (Normals.Count > 0)
            {
                Normals.Add((Normals[a] + Normals[b]).normalized);
            }

            if (Tangents.Count > 0)
            {
                var direction = ((Vector3)Tangents[a] + (Vector3)Tangents[b]).normalized;
                Tangents.Add(new Vector4(direction.x, direction.y, direction.z, Tangents[a].w));
            }

            if (Colors.Count > 0)
            {
                Colors.Add((Colors[a] + Colors[b]) * 0.5f);
            }

            foreach (var uv in Uvs)
            {
                if (uv.Count > 0)
                {
                    uv.Add((uv[a] + uv[b]) * 0.5f);
                }
            }

            return Positions.Count - 1;
        }
    }
}
