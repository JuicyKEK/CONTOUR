using System.Collections.Generic;
using Game.Scripts.SpaceWarp.EditorTools;
using UnityEngine;

namespace Game.TestScenes.SpaceWarp.EditorTools
{
    /// <summary>
    /// Стены, пол и потолок пробного коридора с проёмами под двери. Подсетки: панель, штукатурка, пол, потолок. Текстура ложится
    /// как в сетках жилого комплекса: одна единица uv на метр. Все поверхности нарезаны по одним и тем же z, поэтому стыки без щелей.
    /// </summary>
    public static class SpaceWarpCorridorSurface
    {
        private const int Panel = 0;
        private const int Plaster = 1;
        private const int Floor = 2;
        private const int Ceiling = 3;

        /// <summary>size - ширина, высота, длина; doorOpening - ширина и высота проёма; west и east - середины проёмов по z.</summary>
        public static MeshSurface Build(Vector3 size, float panelHeight, Vector2 doorOpening, IReadOnlyList<float> west, IReadOnlyList<float> east)
        {
            var surface = new MeshSurface();

            for (int i = 0; i <= Ceiling; i++)
            {
                surface.Submeshes.Add(new List<int>());
            }

            float side = size.x * 0.5f;
            float[] heights = { 0f, panelHeight, doorOpening.y, size.y };
            var cuts = new SortedSet<float> { 0f, size.z };

            foreach (var doors in new[] { west, east })
            {
                foreach (float door in doors)
                {
                    cuts.Add(door - doorOpening.x * 0.5f);
                    cuts.Add(door + doorOpening.x * 0.5f);
                }
            }

            float from = 0f;

            foreach (float to in cuts)
            {
                if (to <= from)
                {
                    continue;
                }

                AddQuad(surface, Floor, new Vector3(-side, 0f, from), Vector3.right * size.x, Vector3.forward * (to - from), Vector3.up);
                AddQuad(surface, Ceiling, new Vector3(-side, size.y, from), Vector3.right * size.x, Vector3.forward * (to - from), Vector3.down);

                for (int i = 0; i < heights.Length - 1; i++)
                {
                    bool isAboveDoor = heights[i] >= doorOpening.y;
                    var up = Vector3.up * (heights[i + 1] - heights[i]);

                    if (isAboveDoor || !IsInDoor(west, doorOpening.x, (from + to) * 0.5f))
                    {
                        AddQuad(surface, i == 0 ? Panel : Plaster, new Vector3(-side, heights[i], from), Vector3.forward * (to - from), up, Vector3.right);
                    }

                    if (isAboveDoor || !IsInDoor(east, doorOpening.x, (from + to) * 0.5f))
                    {
                        AddQuad(surface, i == 0 ? Panel : Plaster, new Vector3(side, heights[i], from), Vector3.forward * (to - from), up, Vector3.left);
                    }
                }

                from = to;
            }

            for (int i = 0; i < heights.Length - 1; i++)
            {
                var up = Vector3.up * (heights[i + 1] - heights[i]);
                AddQuad(surface, i == 0 ? Panel : Plaster, new Vector3(-side, heights[i], 0f), Vector3.right * size.x, up, Vector3.forward);
                AddQuad(surface, i == 0 ? Panel : Plaster, new Vector3(-side, heights[i], size.z), Vector3.right * size.x, up, Vector3.back);
            }

            return surface;
        }

        private static bool IsInDoor(IReadOnlyList<float> doors, float width, float z)
        {
            foreach (float door in doors)
            {
                if (Mathf.Abs(z - door) < width * 0.5f)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Прямоугольник от угла: u идёт вдоль along, v - вдоль across, обе в метрах от начала коридора.</summary>
        private static void AddQuad(MeshSurface surface, int submesh, Vector3 corner, Vector3 along, Vector3 across, Vector3 normal)
        {
            int first = surface.Positions.Count;
            var u = along.normalized;
            var v = across.normalized;
            float side = Vector3.Dot(Vector3.Cross(normal, u), v) > 0f ? 1f : -1f;

            for (int i = 0; i < 4; i++)
            {
                var point = corner + (i == 1 || i == 2 ? along : Vector3.zero) + (i >= 2 ? across : Vector3.zero);
                surface.Positions.Add(point);
                surface.Normals.Add(normal);
                surface.Tangents.Add(new Vector4(u.x, u.y, u.z, side));
                surface.Uvs[0].Add(new Vector2(Vector3.Dot(point, u), Vector3.Dot(point, v)));
            }

            bool isFacing = Vector3.Dot(Vector3.Cross(along, across), normal) > 0f;
            surface.Submeshes[submesh].AddRange(isFacing
                ? new[] { first, first + 1, first + 2, first, first + 2, first + 3 }
                : new[] { first, first + 2, first + 1, first, first + 3, first + 2 });
        }
    }
}
