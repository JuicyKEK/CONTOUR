using System.Collections.Generic;
using UnityEngine;

namespace Game.Scripts.LocationFloors.External.View
{
    /// <summary>
    /// Зона видимости - комната или коридор: один или несколько прямоугольных объёмов (Boxes, координаты мира) и
    /// фоновые эффекты в них (Effects). LocationZonesController рисует эффекты зоны, в которой камера, и зон рядом
    /// с ней через открытые проходы (LocationZonePassage).
    ///
    /// Зоны строит кнопка в инспекторе LocationZonesController по оболочкам комнат сцены. Объёмы можно поправить
    /// руками: у выделенной зоны в окне Scene есть ручки. Чтобы повторное построение не затёрло правку, включите
    /// Is Manual.
    /// </summary>
    public class LocationZone : MonoBehaviour
    {
        [Tooltip("Объёмы зоны в координатах мира: камера в зоне, когда она внутри любого из них.")]
        [SerializeField] private List<Bounds> m_Boxes = new();
        [Tooltip("Фоновые эффекты зоны. Эффект может быть в нескольких зонах (облако пыли на две комнаты) - тогда он " +
                 "рисуется, когда нужна любая из них.")]
        [SerializeField] private List<LocationFloorEffectView> m_Effects = new();
        [Tooltip("Оболочки комнат, по которым построена зона: по ним повторное построение находит её снова.")]
        [SerializeField] private List<Renderer> m_Geometry = new();
        [Tooltip("Зона задана или поправлена вручную: повторное построение не меняет её объёмы и эффекты, только " +
                 "строит к ней проходы.")]
        [SerializeField] private bool m_IsManual;

        public IReadOnlyList<Bounds> Boxes => m_Boxes;
        public IReadOnlyList<LocationFloorEffectView> Effects => m_Effects;
        public IReadOnlyList<Renderer> Geometry => m_Geometry;
        public bool IsManual => m_IsManual;

        public bool Contains(Vector3 point)
        {
            for (int i = 0; i < m_Boxes.Count; i++)
            {
                if (m_Boxes[i].Contains(point))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Середина самого большого объёма - для подписей и линий в окне Scene.
        /// </summary>
        public Vector3 GetCentre()
        {
            var centre = transform.position;
            float biggest = -1f;

            for (int i = 0; i < m_Boxes.Count; i++)
            {
                var size = m_Boxes[i].size;
                float volume = size.x * size.y * size.z;

                if (volume > biggest)
                {
                    biggest = volume;
                    centre = m_Boxes[i].center;
                }
            }

            return centre;
        }

        public void DrawGizmos(Color color)
        {
            Gizmos.color = color;

            for (int i = 0; i < m_Boxes.Count; i++)
            {
                Gizmos.DrawWireCube(m_Boxes[i].center, m_Boxes[i].size);
            }
        }

        private void OnDrawGizmosSelected()
        {
            DrawGizmos(new Color(0.2f, 1f, 0.4f));
            Gizmos.color = new Color(0.2f, 1f, 0.4f, 0.08f);

            for (int i = 0; i < m_Boxes.Count; i++)
            {
                Gizmos.DrawCube(m_Boxes[i].center, m_Boxes[i].size);
            }

            // Линии к эффектам зоны.
            var centre = GetCentre();
            Gizmos.color = new Color(1f, 0.85f, 0.2f);

            foreach (var effect in m_Effects)
            {
                if (effect != null)
                {
                    Gizmos.DrawLine(centre, effect.transform.position);
                    Gizmos.DrawWireSphere(effect.transform.position, 0.15f);
                }
            }
        }
    }
}
