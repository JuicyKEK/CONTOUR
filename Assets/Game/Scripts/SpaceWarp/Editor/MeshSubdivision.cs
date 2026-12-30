using System.Collections.Generic;
using UnityEngine;

namespace Game.Scripts.SpaceWarp.EditorTools
{
    /// <summary>
    /// Режет пополам рёбра длиннее заданного, пока такие есть. Резать ли ребро, решает только само ребро, а не треугольник:
    /// у соседей общее ребро делится одинаково, и щелей на стыках не появляется.
    /// </summary>
    public static class MeshSubdivision
    {
        private const int MaxPasses = 16;

        /// <summary>scale - масштаб предмета в сцене: длина рёбер считается в метрах сцены. Возвращает, изменилась ли сетка.</summary>
        public static bool Split(MeshSurface surface, Vector3 scale, float maxEdge)
        {
            var middles = new Dictionary<long, int>();
            bool isChanged = false;

            for (int pass = 0; pass < MaxPasses; pass++)
            {
                bool isPassChanged = false;

                for (int i = 0; i < surface.Submeshes.Count; i++)
                {
                    var triangles = surface.Submeshes[i];
                    var result = new List<int>(triangles.Count * 2);

                    for (int k = 0; k < triangles.Count; k += 3)
                    {
                        isPassChanged |= SplitTriangle(surface, middles, scale, maxEdge * maxEdge, triangles[k], triangles[k + 1], triangles[k + 2], result);
                    }

                    surface.Submeshes[i] = result;
                }

                if (!isPassChanged)
                {
                    break;
                }

                isChanged = true;
            }

            return isChanged;
        }

        private static bool SplitTriangle(MeshSurface surface, Dictionary<long, int> middles, Vector3 scale, float maxSquare, int a, int b, int c, List<int> result)
        {
            bool isAb = GetSquare(surface, scale, a, b) > maxSquare;
            bool isBc = GetSquare(surface, scale, b, c) > maxSquare;
            bool isCa = GetSquare(surface, scale, c, a) > maxSquare;
            int count = (isAb ? 1 : 0) + (isBc ? 1 : 0) + (isCa ? 1 : 0);

            if (count == 0)
            {
                Add(result, a, b, c);

                return false;
            }

            if (count == 3)
            {
                int ab = GetMiddle(surface, middles, a, b);
                int bc = GetMiddle(surface, middles, b, c);
                int ca = GetMiddle(surface, middles, c, a);
                Add(result, a, ab, ca);
                Add(result, ab, b, bc);
                Add(result, ca, bc, c);
                Add(result, ab, bc, ca);

                return true;
            }

            // Поворот вершин по кругу: режется AB, а при двух рёбрах - AB и BC.
            while (count == 1 ? !isAb : isCa)
            {
                (a, b, c) = (b, c, a);
                (isAb, isBc, isCa) = (isBc, isCa, isAb);
            }

            int first = GetMiddle(surface, middles, a, b);

            if (count == 1)
            {
                Add(result, a, first, c);
                Add(result, first, b, c);

                return true;
            }

            int second = GetMiddle(surface, middles, b, c);
            Add(result, first, b, second);

            if (GetSquare(surface, scale, a, second) < GetSquare(surface, scale, first, c))
            {
                Add(result, a, first, second);
                Add(result, a, second, c);
            }
            else
            {
                Add(result, a, first, c);
                Add(result, first, second, c);
            }

            return true;
        }

        private static float GetSquare(MeshSurface surface, Vector3 scale, int a, int b)
        {
            return Vector3.Scale(surface.Positions[a] - surface.Positions[b], scale).sqrMagnitude;
        }

        private static int GetMiddle(MeshSurface surface, Dictionary<long, int> middles, int a, int b)
        {
            long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;

            if (!middles.TryGetValue(key, out int middle))
            {
                middle = surface.AddMiddle(a, b);
                middles.Add(key, middle);
            }

            return middle;
        }

        private static void Add(List<int> result, int a, int b, int c)
        {
            result.Add(a);
            result.Add(b);
            result.Add(c);
        }
    }
}
