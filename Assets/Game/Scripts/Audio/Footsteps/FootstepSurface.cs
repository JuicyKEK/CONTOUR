using System;
using UnityEngine;

namespace Game.Scripts.Audio.Footsteps
{
    /// <summary>
    /// Явная метка поверхности для шагов: вешается на пол (или на общий родитель нескольких полов) - самый
    /// надёжный способ, не зависит от материалов. Сменить поверхность на лету (пол залило водой) - <see cref="SetSurface"/>.
    /// Объёмы (<see cref="Area"/>) - части пола с другой поверхностью, когда пол нескольких комнат - один коллайдер
    /// (паркет в комнатах, плитка в кухне и коридоре): точка шага в объёме - звучит его поверхность.
    /// </summary>
    public class FootstepSurface : MonoBehaviour
    {
        [Serializable]
        public struct Area
        {
            [Tooltip("Что это (для себя), например 'Floor_5 W3 спальня'.")]
            public string Name;

            [Tooltip("Центр объёма в осях этого объекта.")]
            public Vector3 Center;

            [Tooltip("Размер объёма в осях этого объекта.")]
            public Vector3 Size;

            public FootstepSurfaceSO Surface;
        }

        [SerializeField] private FootstepSurfaceSO m_Surface;
        [Tooltip("Части пола с другой поверхностью (например комнаты с паркетом, когда пол всей квартиры - один коллайдер). " +
                 "Точка шага в объёме - звучит его поверхность, иначе - Surface. Объёмы видны в сцене, когда объект выбран.")]
        [SerializeField] private Area[] m_Areas = Array.Empty<Area>();

        /// <summary>
        /// Растёт при каждой смене поверхности на лету - по нему кеш поверхностей понимает, что его пора сбросить.
        /// </summary>
        public static int Version { get; private set; }

        public FootstepSurfaceSO Surface => m_Surface;

        public bool HasAreas => m_Areas != null && m_Areas.Length > 0;

        /// <summary>
        /// Поверхность в точке шага: в одном из объёмов - его, иначе общая.
        /// </summary>
        public FootstepSurfaceSO GetSurface(Vector3 point)
        {
            if (HasAreas)
            {
                var local = transform.InverseTransformPoint(point);

                foreach (var area in m_Areas)
                {
                    if (area.Surface != null && new Bounds(area.Center, area.Size).Contains(local))
                    {
                        return area.Surface;
                    }
                }
            }

            return m_Surface;
        }

        public void SetSurface(FootstepSurfaceSO surface)
        {
            m_Surface = surface;
            Version++;
        }

        private void OnDrawGizmosSelected()
        {
            if (!HasAreas)
            {
                return;
            }

            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.color = new Color(1f, 0.6f, 0.2f);

            foreach (var area in m_Areas)
            {
                Gizmos.DrawWireCube(area.Center, area.Size);
            }
        }
    }
}
