using UnityEngine;

namespace Game.Scripts.ItemInspection
{
    /// <summary>
    /// Как предмет стоит перед камерой осмотра: где, каким поворотом и в каком размере (в него он и летит).
    /// </summary>
    public struct ItemInspectionPose
    {
        public Vector3 Position;
        public Quaternion Rotation;
        public float Scale;
        // Во сколько раз предмет можно увеличить: сколько просили или меньше, если он упёрся бы в камеру.
        public float MaxZoom;

        /// <summary>
        /// Предмет в distance метрах перед камерой: описанная вокруг него сфера занимает screenSize высоты экрана и
        /// поднята от его центра на screenOffsetY.
        /// </summary>
        public static ItemInspectionPose Create(Camera camera, Quaternion itemRotation, float itemRadius, float distance,
            float screenSize, float screenOffsetY, float maxZoom)
        {
            var cameraTransform = camera.transform;
            float halfHeight = distance * Mathf.Tan(camera.fieldOfView * 0.5f * Mathf.Deg2Rad);

            // Как ни поверни предмет, ближняя плоскость камеры его не режет: вся сфера вокруг него остаётся перед ней.
            float freeDistance = distance - camera.nearClipPlane;

            return new ItemInspectionPose
            {
                Position = cameraTransform.position + cameraTransform.forward * distance +
                           cameraTransform.up * (2f * halfHeight * screenOffsetY),
                Rotation = GetRotation(cameraTransform, itemRotation),
                Scale = halfHeight * screenSize / itemRadius,
                MaxZoom = Mathf.Max(1f, Mathf.Min(maxZoom, freeDistance / (halfHeight * screenSize)))
            };
        }

        /// <summary>
        /// Предмет показывается так, как стоял относительно игрока, но без наклона камеры: если игрок смотрел на лежащий
        /// внизу предмет, перед камерой он не будет "смотреть" на игрока сверху.
        /// </summary>
        private static Quaternion GetRotation(Transform cameraTransform, Quaternion itemRotation)
        {
            Vector3 flatForward = Vector3.ProjectOnPlane(cameraTransform.forward, Vector3.up);

            if (flatForward.sqrMagnitude < 0.0001f)
            {
                flatForward = Vector3.ProjectOnPlane(cameraTransform.up, Vector3.up);
            }

            var yaw = Quaternion.LookRotation(flatForward.normalized, Vector3.up);
            return cameraTransform.rotation * (Quaternion.Inverse(yaw) * itemRotation);
        }
    }
}
