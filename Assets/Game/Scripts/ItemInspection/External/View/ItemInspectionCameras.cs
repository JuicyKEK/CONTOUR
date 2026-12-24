using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Game.Scripts.ItemInspection.View
{
    /// <summary>
    /// Картинка осмотра. Предмет рисует отдельная камера (Overlay), которая на время осмотра встаёт в стек основной,
    /// поэтому он не размыт и не проваливается в стены. Основная камера перестаёт видеть слой предмета, а то, что она
    /// видит, размывает Volume с глубиной резкости.
    /// </summary>
    public sealed class ItemInspectionCameras
    {
        private readonly Camera m_InspectionCamera;
        private readonly Volume m_BlurVolume;
        private readonly Object m_LogContext;

        private Camera m_BaseCamera;
        private int m_BaseCullingMask;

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
        /// Основная камера снова видит всё, что видела, камера осмотра выключена, размытия нет.
        /// </summary>
        public void Hide()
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
