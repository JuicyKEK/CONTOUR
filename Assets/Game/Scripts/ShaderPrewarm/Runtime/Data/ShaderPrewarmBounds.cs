using UnityEngine;

namespace Game.Scripts.ShaderPrewarm.Runtime.Data
{
    /// <summary>
    /// Границы эффекта для камеры прогрева (<see cref="Interfaces.IShaderPrewarmSource.TryGetPrewarmBounds"/>):
    /// собирает границы рендереров, в том числе выключенных, - у выключенного объекта Renderer.bounds не считаются,
    /// поэтому границы берутся из меша и положения объекта.
    /// </summary>
    public static class ShaderPrewarmBounds
    {
        /// <summary>
        /// Добавить к границам рендерер с этим мешем.
        /// </summary>
        public static void Encapsulate(ref Bounds bounds, ref bool hasBounds, Renderer renderer, Mesh mesh)
        {
            if (renderer == null)
            {
                return;
            }

            Bounds rendererBounds;

            if (mesh == null || renderer.isPartOfStaticBatch)
            {
                // Меш части статического батча - склеенный меш куска сцены в мировых координатах: берутся границы
                // самой части, а у выключенной - только её место.
                rendererBounds = renderer.gameObject.activeInHierarchy
                    ? renderer.bounds
                    : new Bounds(renderer.transform.position, Vector3.zero);
            }
            else
            {
                rendererBounds = TransformBounds(renderer.transform.localToWorldMatrix, mesh.bounds);
            }

            Encapsulate(ref bounds, ref hasBounds, rendererBounds);
        }

        /// <summary>
        /// Добавить к границам ещё одни.
        /// </summary>
        public static void Encapsulate(ref Bounds bounds, ref bool hasBounds, Bounds add)
        {
            if (hasBounds)
            {
                bounds.Encapsulate(add);
            }
            else
            {
                bounds = add;
                hasBounds = true;
            }
        }

        private static Bounds TransformBounds(Matrix4x4 matrix, Bounds local)
        {
            Vector3 x = matrix.MultiplyVector(new Vector3(local.extents.x, 0f, 0f));
            Vector3 y = matrix.MultiplyVector(new Vector3(0f, local.extents.y, 0f));
            Vector3 z = matrix.MultiplyVector(new Vector3(0f, 0f, local.extents.z));
            var extents = new Vector3(
                Mathf.Abs(x.x) + Mathf.Abs(y.x) + Mathf.Abs(z.x),
                Mathf.Abs(x.y) + Mathf.Abs(y.y) + Mathf.Abs(z.y),
                Mathf.Abs(x.z) + Mathf.Abs(y.z) + Mathf.Abs(z.z));

            return new Bounds(matrix.MultiplyPoint3x4(local.center), extents * 2f);
        }
    }
}
