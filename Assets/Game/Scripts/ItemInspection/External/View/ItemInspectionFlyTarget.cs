using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Scripts.ItemInspection.View
{
    /// <summary>
    /// Точка, куда улетает предмет. Свой объект на сцене у предмета (например, кассетный плеер) - его позиция.
    /// Элемент интерфейса (по умолчанию - панель инвентаря) - место после его последнего элемента: ряд ячеек
    /// выровнен по центру, новая ячейка встаёт справа, а весь ряд сдвигается на половину шага влево.
    /// </summary>
    public sealed class ItemInspectionFlyTarget
    {
        private readonly RectTransform m_DefaultTarget;
        private readonly List<RectTransform> m_SlotsBuffer = new();

        public ItemInspectionFlyTarget(RectTransform defaultTarget)
        {
            m_DefaultTarget = defaultTarget;
        }

        /// <summary>
        /// itemTarget - куда улетает этот предмет, null - куда все. Точка интерфейса - на той же глубине перед камерой, на
        /// которой сейчас предмет.
        /// </summary>
        public Vector3 GetWorldPoint(Transform itemTarget, Camera camera, Vector3 itemPosition)
        {
            if (itemTarget != null && itemTarget is not RectTransform)
            {
                return itemTarget.position;
            }

            var uiTarget = itemTarget as RectTransform;
            Vector2 screenPoint = GetScreenPoint(uiTarget != null ? uiTarget : m_DefaultTarget);
            var cameraTransform = camera.transform;
            float depth = Vector3.Dot(itemPosition - cameraTransform.position, cameraTransform.forward);

            return camera.ScreenToWorldPoint(new Vector3(screenPoint.x, screenPoint.y, Mathf.Max(depth, 0.1f)));
        }

        private Vector2 GetScreenPoint(RectTransform target)
        {
            if (target == null)
            {
                return new Vector2(Screen.width * 0.5f, Screen.height * 0.1f);
            }

            m_SlotsBuffer.Clear();

            foreach (Transform child in target)
            {
                if (child.gameObject.activeSelf && child is RectTransform slot)
                {
                    m_SlotsBuffer.Add(slot);
                }
            }

            var canvas = target.GetComponentInParent<Canvas>();
            float scale = canvas != null ? canvas.scaleFactor : 1f;

            if (m_SlotsBuffer.Count == 0)
            {
                // Панель пуста: новый элемент встанет посередине у её верхнего края.
                var corners = new Vector3[4];
                target.GetWorldCorners(corners);
                return new Vector2((corners[1].x + corners[2].x) * 0.5f, corners[1].y - 40f * scale);
            }

            var layout = target.GetComponent<HorizontalLayoutGroup>();
            float step = m_SlotsBuffer.Count >= 2
                ? m_SlotsBuffer[1].position.x - m_SlotsBuffer[0].position.x
                : (m_SlotsBuffer[0].rect.width + (layout != null ? layout.spacing : 0f)) * scale;

            Vector3 last = m_SlotsBuffer[m_SlotsBuffer.Count - 1].position;
            return new Vector2(last.x + step * 0.5f, last.y);
        }
    }
}
