using UnityEngine;
using UnityEngine.Rendering;

namespace Game.Scripts.SludgeSubmerge.External.View
{
    /// <summary>
    /// Камера под поверхностью чёрной жижи (монстр в ванне топит игрока): перед лицом поднимаются пузырьки, вокруг -
    /// чёрная муть, в которой видно только то, что в нескольких сантиметрах от глаз, дальше - чернота. Муть, пузырьки
    /// и слабый свет для бликов на них (m_Effect) включены только на те кадры, которые камера рисует из-под
    /// поверхности, и стоят в камере. Камера вынырнула или ушла из ванны (загрузка сохранения), выключен этаж или
    /// выгружена сцена - эффекта нет.
    /// Проверка и перестановка - перед отрисовкой кадра камеры (RenderPipelineManager.beginCameraRendering): камера
    /// убийства встаёт в кость глаз позже Update, а так муть появляется в том же кадре, в котором камера ушла под
    /// поверхность. Так же работает и в сцене просмотра противников.
    /// Не класть под объект с неравномерным масштабом (например, под саму поверхность) - муть должна оставаться шаром.
    /// </summary>
    public class SludgeSubmergeView : MonoBehaviour
    {
        [Tooltip("Поверхность жижи: по её границам сверху - где жижа, по верхней границе - высота поверхности.")]
        [SerializeField] private Renderer m_Surface;

        [Tooltip("Камера, для которой эффект. Пусто - главная камера (Camera.main).")]
        [SerializeField] private Camera m_Camera;

        [Tooltip("Глубина жижи под поверхностью, м: камера ниже - уже не в жиже (например, этажом ниже).")]
        [SerializeField, Min(0.01f)] private float m_Depth = 0.6f;

        [Tooltip("Муть, пузырьки и слабый свет для бликов на них (в сцене выключен): на время погружения встаёт в камеру.")]
        [SerializeField] private GameObject m_Effect;

        [Tooltip("Пузырьки перед лицом - частицы внутри m_Effect, в мировых координатах: поднимаются, пока камеру тянет вниз.")]
        [SerializeField] private ParticleSystem m_Bubbles;

        /// <summary>Последний кадр камера рисовала из-под поверхности (эффект включён) - для отладки и проверок.</summary>
        public bool IsSubmerged { get; private set; }

        private void OnEnable()
        {
            RenderPipelineManager.beginCameraRendering += OnBeginCameraRendering;
        }

        private void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
            IsSubmerged = false;
        }

        private void OnBeginCameraRendering(ScriptableRenderContext context, Camera renderingCamera)
        {
            var target = m_Camera != null ? m_Camera : Camera.main;

            if (renderingCamera != target || m_Surface == null || m_Effect == null)
            {
                return;
            }

            var cameraTransform = renderingCamera.transform;
            bool isSubmerged = IsUnderSurface(cameraTransform.position);

            if (isSubmerged)
            {
                m_Effect.transform.SetPositionAndRotation(cameraTransform.position, cameraTransform.rotation);
            }

            if (m_Effect.activeSelf != isSubmerged)
            {
                ShowEffect(isSubmerged);
            }

            IsSubmerged = isSubmerged;
        }

        private bool IsUnderSurface(Vector3 point)
        {
            var bounds = m_Surface.bounds;
            float surfaceHeight = bounds.max.y;

            return point.y < surfaceHeight && point.y > surfaceHeight - m_Depth
                   && point.x > bounds.min.x && point.x < bounds.max.x
                   && point.z > bounds.min.z && point.z < bounds.max.z;
        }

        private void ShowEffect(bool isVisible)
        {
            if (m_Bubbles != null && !isVisible)
            {
                m_Bubbles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }

            m_Effect.SetActive(isVisible);

            if (m_Bubbles != null && isVisible)
            {
                m_Bubbles.Play(true);
            }
        }
    }
}
