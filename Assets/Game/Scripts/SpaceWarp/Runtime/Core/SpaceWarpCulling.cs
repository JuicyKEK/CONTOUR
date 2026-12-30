using UnityEngine;

namespace Game.Scripts.SpaceWarp.Core
{
    /// <summary>
    /// Отбор видимого для гнутого мира. Unity отбирает предметы и лампы по прямому миру, а гнутое место может попасть в кадр сбоку:
    /// отбор расширяется до коробки, в которую входят и обзор камеры, и вся зона.
    /// </summary>
    public static class SpaceWarpCulling
    {
        /// <param name="distance">Дальше этого от камеры ничего не рисуется, м.</param>
        /// <param name="min">Угол коробки зоны в её координатах.</param>
        /// <param name="max">Противоположный угол коробки зоны.</param>
        public static Matrix4x4 GetMatrix(Camera camera, in Matrix4x4 worldToZone, float distance, Vector3 min, Vector3 max)
        {
            var cameraToZone = worldToZone * camera.cameraToWorldMatrix;
            float far = Mathf.Min(camera.farClipPlane, distance);
            float halfHeight = camera.orthographic ? camera.orthographicSize : far * Mathf.Tan(camera.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float halfWidth = halfHeight * camera.aspect;

            Include(cameraToZone.MultiplyPoint3x4(Vector3.zero), ref min, ref max);
            // В пространстве камеры взгляд идёт по -z.
            Include(cameraToZone.MultiplyPoint3x4(new Vector3(-halfWidth, -halfHeight, -far)), ref min, ref max);
            Include(cameraToZone.MultiplyPoint3x4(new Vector3(halfWidth, -halfHeight, -far)), ref min, ref max);
            Include(cameraToZone.MultiplyPoint3x4(new Vector3(-halfWidth, halfHeight, -far)), ref min, ref max);
            Include(cameraToZone.MultiplyPoint3x4(new Vector3(halfWidth, halfHeight, -far)), ref min, ref max);

            return Matrix4x4.Ortho(min.x, max.x, min.y, max.y, min.z, max.z) * Matrix4x4.Scale(new Vector3(1f, 1f, -1f)) * worldToZone;
        }

        private static void Include(Vector3 point, ref Vector3 min, ref Vector3 max)
        {
            min = Vector3.Min(min, point);
            max = Vector3.Max(max, point);
        }
    }
}
