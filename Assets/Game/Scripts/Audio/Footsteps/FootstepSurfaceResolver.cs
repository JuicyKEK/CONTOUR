using System.Collections.Generic;
using UnityEngine;

namespace Game.Scripts.Audio.Footsteps
{
    /// <summary>
    /// Поверхность под коллайдером с запоминанием: поиск (GetComponentInParent, материалы) идёт один раз на коллайдер,
    /// дальше - одно обращение к словарю по id коллайдера. Кеш сбрасывается, если поверхность сменили на лету
    /// (<see cref="FootstepSurface.SetSurface"/>) или в нём накопилось слишком много записей (выгруженные локации).
    /// Если у метки коллайдера есть объёмы (<see cref="FootstepSurface.HasAreas"/>), запоминается метка, а поверхность
    /// берётся по точке шага.
    /// </summary>
    public sealed class FootstepSurfaceResolver
    {
        private struct Entry
        {
            public FootstepSurface AreaMarker;
            public FootstepSurfaceSO Surface;
        }

        private const int MaxCacheSize = 4096;

        private readonly FootstepSurfaceLibrarySO m_Library;
        private readonly Dictionary<int, Entry> m_Cache = new();
        private int m_CacheVersion;

        public FootstepSurfaceResolver(FootstepSurfaceLibrarySO library)
        {
            m_Library = library;
            m_CacheVersion = FootstepSurface.Version;
        }

        public FootstepSurfaceSO Default => m_Library != null ? m_Library.DefaultSurface : null;

        public FootstepSurfaceSO Resolve(Collider collider, Vector3 point)
        {
            if (collider == null)
            {
                return Default;
            }

            if (m_CacheVersion != FootstepSurface.Version || m_Cache.Count >= MaxCacheSize)
            {
                m_Cache.Clear();
                m_CacheVersion = FootstepSurface.Version;
            }

            int id = collider.GetInstanceID();

            if (!m_Cache.TryGetValue(id, out var entry))
            {
                entry = Find(collider);
                m_Cache[id] = entry;
            }

            var surface = entry.AreaMarker != null ? entry.AreaMarker.GetSurface(point) : entry.Surface;
            return surface != null ? surface : Default;
        }

        private Entry Find(Collider collider)
        {
            var marker = collider.GetComponentInParent<FootstepSurface>();

            if (marker != null && marker.HasAreas)
            {
                return new Entry { AreaMarker = marker };
            }

            if (marker != null && marker.Surface != null)
            {
                return new Entry { Surface = marker.Surface };
            }

            if (m_Library == null)
            {
                return default;
            }

            if (m_Library.TryGet(collider.sharedMaterial, out var byPhysics))
            {
                return new Entry { Surface = byPhysics };
            }

            if (collider.TryGetComponent(out Renderer renderer) && m_Library.TryGet(renderer.sharedMaterial, out var byMaterial))
            {
                return new Entry { Surface = byMaterial };
            }

            return default;
        }
    }
}
