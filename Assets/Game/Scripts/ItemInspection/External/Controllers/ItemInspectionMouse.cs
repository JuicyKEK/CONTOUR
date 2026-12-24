using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace Game.Scripts.ItemInspection.Controllers
{
    /// <summary>
    /// Мышь в окне осмотра: зажав ЛКМ, предмет крутят, колёсиком - приближают и отдаляют.
    /// </summary>
    public sealed class ItemInspectionMouse
    {
        // Размер предмета без приближения и во сколько раз его можно увеличить.
        private float m_BaseScale;
        private float m_MaxZoom;
        private float m_TargetZoom = 1f;
        private float m_ZoomVelocity;
        private bool m_IsDragging;

        /// <summary>
        /// Приближение колёсиком - множитель к размеру предмета при осмотре.
        /// </summary>
        public float Zoom { get; private set; } = 1f;

        public void Begin(float baseScale, float maxZoom)
        {
            m_BaseScale = baseScale;
            m_MaxZoom = maxZoom;
            m_TargetZoom = 1f;
            m_ZoomVelocity = 0f;
            Zoom = 1f;
            Release();
        }

        /// <summary>
        /// Предмет больше не держат: чтобы крутить дальше, надо нажать ЛКМ снова.
        /// </summary>
        public void Release()
        {
            m_IsDragging = false;
        }

        /// <summary>
        /// rotateSpeed - градусов на пиксель при высоте экрана 1080.
        /// </summary>
        public void UpdateRotation(Transform item, Camera camera, float rotateSpeed)
        {
            var mouse = Mouse.current;

            if (mouse == null)
            {
                return;
            }

            // Нажатие на кнопке "Принять" не начинает вращение.
            if (mouse.leftButton.wasPressedThisFrame && !IsPointerOverUI())
            {
                m_IsDragging = true;
            }

            if (!mouse.leftButton.isPressed)
            {
                m_IsDragging = false;
            }

            if (!m_IsDragging)
            {
                return;
            }

            Vector2 delta = mouse.delta.ReadValue();
            float speed = rotateSpeed * 1080f / Mathf.Max(Screen.height, 1);
            var cameraTransform = camera.transform;

            // Мышь вправо - ближняя к игроку сторона предмета уходит вправо, мышь вверх - вверх.
            item.Rotate(cameraTransform.up, -delta.x * speed, Space.World);
            item.Rotate(cameraTransform.right, delta.y * speed, Space.World);
        }

        /// <summary>
        /// zoomStep - на сколько меняется размер за щелчок колёсика (0.15 - на 15 %), smoothTime - за сколько секунд
        /// размер его догоняет.
        /// </summary>
        public void UpdateZoom(Transform item, float zoomStep, float minZoom, float smoothTime)
        {
            var mouse = Mouse.current;

            if (mouse == null)
            {
                return;
            }

            // Щелчок колёсика - 1 (или 120 в Windows, если в настройках Input System Scroll Delta Behavior - платформенный
            // диапазон): за кадр больше одного щелчка не считается.
            float notches = Mathf.Clamp(mouse.scroll.ReadValue().y, -1f, 1f);

            // Колёсико от себя - предмет крупнее (ближе), на себя - мельче.
            if (notches != 0f)
            {
                m_TargetZoom = Mathf.Clamp(m_TargetZoom * Mathf.Pow(1f + zoomStep, notches), minZoom, m_MaxZoom);
            }

            Zoom = Mathf.SmoothDamp(Zoom, m_TargetZoom, ref m_ZoomVelocity, smoothTime, Mathf.Infinity, Time.unscaledDeltaTime);
            item.localScale = Vector3.one * (m_BaseScale * Zoom);
        }

        private static bool IsPointerOverUI()
        {
            return EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
        }
    }
}
