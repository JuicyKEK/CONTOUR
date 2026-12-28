using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Game.Scripts.ItemInspection.View
{
    /// <summary>
    /// Картинка осмотра. Предмет рисует отдельная камера (Overlay), которая на время осмотра встаёт в стек основной,
    /// поэтому он не размыт и не проваливается в стены. Основная камера перестаёт видеть слой предмета, а то, что она
    /// видит, размывает Volume с глубиной резкости.
    /// Камера осмотра лежит в префабе игрока, но на время осмотра отцепляется от него и стоит на месте: тело игрока могут
    /// повернуть и под открытым окном (подбор ключа двойняшек), а предмет летит в точку, посчитанную при открытии.
    /// </summary>
    public sealed class ItemInspectionCameras
    {
        private readonly Camera m_InspectionCamera;
        private readonly Volume m_BlurVolume;
        private readonly Object m_LogContext;

        private Camera m_BaseCamera;
        private int m_BaseCullingMask;

        // Где камера осмотра лежит в префабе игрока.
        private Transform m_CameraParent;
        private Vector3 m_CameraLocalPosition;
        private Quaternion m_CameraLocalRotation;
        private bool m_IsCameraDetached;

        public ItemInspectionCameras(Camera inspectionCamera, Volume blurVolume, Object logContext)
        {
            m_InspectionCamera = inspectionCamera;
            m_BlurVolume = blurVolume;
            m_LogContext = logContext;
        }

        /// <summary>
        /// Вес размытия: 0 - нет, 1 - полное.
        /// </summary>
        public float Blur { get; private set; }

        public void Show(Camera baseCamera, int layer)
        {
            m_BaseCamera = baseCamera;
            m_BaseCullingMask = baseCamera.cullingMask;
            baseCamera.cullingMask &= ~(1 << layer);

            var cameraTransform = m_InspectionCamera.transform;
            DetachCamera(cameraTransform);
            cameraTransform.SetPositionAndRotation(baseCamera.transform.position, baseCamera.transform.rotation);
            m_InspectionCamera.fieldOfView = baseCamera.fieldOfView;
            m_InspectionCamera.cullingMask = 1 << layer;

            // Свет осмотра освещает только слой предмета: для основной камеры (она этот слой больше не видит)
            // он отсекается и сцену не подсвечивает.
            foreach (var inspectionLight in m_InspectionCamera.GetComponentsInChildren<Light>(true))
            {
                inspectionLight.cullingMask = 1 << layer;
            }

            m_InspectionCamera.gameObject.SetActive(true);

            var baseData = baseCamera.GetUniversalAdditionalCameraData();

            if (baseData.renderType != CameraRenderType.Base)
            {
                Debug.LogWarning($"[ItemInspection] Камера '{baseCamera.name}' не Base - предмет может не отрисоваться.", m_LogContext);
            }

            if (!baseData.cameraStack.Contains(m_InspectionCamera))
            {
                baseData.cameraStack.Add(m_InspectionCamera);
            }
        }

        /// <summary>
        /// Основная камера снова видит всё, что видела, камера осмотра выключена и вернулась к игроку, размытия нет.
        /// </summary>
        public void Hide()
        {
            RestoreView();
            AttachCamera();
        }

        /// <summary>
        /// Игрока удаляют посреди осмотра: то же, но возвращать камеру осмотра некуда - она удаляется вместе с ним.
        /// </summary>
        public void Discard()
        {
            RestoreView();

            if (m_InspectionCamera != null)
            {
                Object.Destroy(m_InspectionCamera.gameObject);
            }
        }

        private void RestoreView()
        {
            if (m_BaseCamera != null)
            {
                m_BaseCamera.cullingMask = m_BaseCullingMask;

                var baseData = m_BaseCamera.GetUniversalAdditionalCameraData();
                baseData.cameraStack.Remove(m_InspectionCamera);
            }

            m_BaseCamera = null;

            if (m_InspectionCamera != null)
            {
                m_InspectionCamera.gameObject.SetActive(false);
            }

            SetBlur(0f);
        }

        // Без родителя камера остаётся в той же сцене, что и игрок, и выгружается вместе с ней.
        private void DetachCamera(Transform cameraTransform)
        {
            m_CameraParent = cameraTransform.parent;
            m_CameraLocalPosition = cameraTransform.localPosition;
            m_CameraLocalRotation = cameraTransform.localRotation;
            m_IsCameraDetached = true;
            cameraTransform.SetParent(null, true);
        }

        private void AttachCamera()
        {
            if (!m_IsCameraDetached)
            {
                return;
            }

            m_IsCameraDetached = false;

            if (m_InspectionCamera == null)
            {
                return;
            }

            var cameraTransform = m_InspectionCamera.transform;
            cameraTransform.SetParent(m_CameraParent, true);
            cameraTransform.SetLocalPositionAndRotation(m_CameraLocalPosition, m_CameraLocalRotation);
        }

        public void SetBlur(float weight)
        {
            Blur = weight;

            if (m_BlurVolume == null)
            {
                return;
            }

            m_BlurVolume.weight = weight;
            m_BlurVolume.enabled = weight > 0f;
        }
    }
}
