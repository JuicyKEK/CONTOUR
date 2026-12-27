using System;
using System.Collections.Generic;
using Game.Scripts.Contracts;
using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.Fearful
{
    /// <summary>
    /// Проёмы комнат и кресло-каталка: какой проём ею перегорожен и проходит ли через неё путь. Считается по месту самого
    /// кресла, а не по вырезу в NavMesh: вырез появляется, только когда оно постояло, и широкий проём целиком не закрывает.
    /// </summary>
    public sealed class EscapePassages
    {
        // Кресло и двойняшки на одном этаже, если по высоте между ними меньше этого, м.
        private const float SameFloorHeight = 1.5f;
        // Кресло стоит в проёме, если от него до линии стены не больше этого, м: в коридоре вплотную к проёму - тоже.
        private const float WallReach = 0.6f;
        // Заехало в проём меньше чем на столько (м) - не перегородило.
        private const float MinOverlap = 0.4f;
        // Путь ближе этого к креслу (м) идёт сквозь него: на столько же NavMesh отступает от стен.
        private const float BodyRadius = 0.15f;

        private readonly FearfulSettings m_Settings;
        private readonly Func<IPassageBlocker> m_Blocker;
        private readonly List<FearfulPassage> m_Passages = new();
        private readonly List<FearfulEscapeArea> m_Areas = new();
        private readonly Vector2[] m_Corners = new Vector2[4];

        public EscapePassages(FearfulSettings settings, Func<IPassageBlocker> blocker)
        {
            m_Settings = settings;
            m_Blocker = blocker;

            if (settings.EscapeAreas == null)
            {
                return;
            }

            foreach (var area in settings.EscapeAreas)
            {
                if (area?.Passages == null)
                {
                    continue;
                }

                foreach (var passage in area.Passages)
                {
                    m_Passages.Add(passage);
                    m_Areas.Add(area);
                }
            }
        }

        /// <summary>
        /// Какие проёмы сейчас перегорожены, по биту на проём: сменилось - пути пора проверить заново.
        /// </summary>
        public int ClosedMask { get; private set; }

        /// <summary>
        /// Посмотреть, где кресло. Раз в кадр.
        /// </summary>
        public void Refresh()
        {
            ClosedMask = 0;

            if (!TryGetBlocker(out var blocker) || !TryFindCorners(blocker))
            {
                return;
            }

            for (int i = 0; i < m_Passages.Count; i++)
            {
                if (IsClosed(m_Passages[i]))
                {
                    ClosedMask |= 1 << i;
                }
            }
        }

        /// <summary>
        /// Один из выходов помещения перегорожен креслом.
        /// </summary>
        public bool HasClosed(FearfulEscapeArea area)
        {
            if (area == null)
            {
                return false;
            }

            for (int i = 0; i < m_Areas.Count; i++)
            {
                if (m_Areas[i] == area && (ClosedMask & (1 << i)) != 0)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Путь (первые count точек) идёт сквозь кресло или мимо него через перегороженный проём.
        /// </summary>
        public bool IsPathBlocked(Vector3[] path, int count)
        {
            if (!TryGetBlocker(out var blocker))
            {
                return false;
            }

            for (int i = 1; i < count; i++)
            {
                if (CrossesBlocker(blocker, path[i - 1], path[i], i == 1) || CrossesClosedPassage(path[i - 1], path[i]))
                {
                    return true;
                }
            }

            return false;
        }

        private bool TryGetBlocker(out IPassageBlocker blocker)
        {
            blocker = m_Blocker?.Invoke();
            return blocker != null && blocker.IsBlocking && m_Settings.RouteSpace != null;
        }

        // Углы кресла на полу, в осях маршрута. False - кресло на другом этаже.
        private bool TryFindCorners(IPassageBlocker blocker)
        {
            var box = blocker.Footprint;

            for (int i = 0; i < m_Corners.Length; i++)
            {
                var corner = new Vector3(i % 2 == 0 ? box.min.x : box.max.x, 0f, i < 2 ? box.min.z : box.max.z);
                corner = m_Settings.RouteSpace.InverseTransformPoint(blocker.Root.TransformPoint(corner));

                if (Mathf.Abs(corner.y) > SameFloorHeight)
                {
                    return false;
                }

                m_Corners[i] = new Vector2(corner.x, corner.z);
            }

            return true;
        }

        private bool IsClosed(FearfulPassage passage)
        {
            var along = passage.To - passage.From;
            float width = along.magnitude;

            if (width < 0.01f)
            {
                return false;
            }

            along /= width;
            var across = new Vector2(-along.y, along.x);
            float left = float.MaxValue, right = float.MinValue, near = float.MaxValue, far = float.MinValue;

            foreach (var corner in m_Corners)
            {
                var offset = corner - passage.From;
                float x = Vector2.Dot(offset, along);
                float z = Vector2.Dot(offset, across);
                left = Mathf.Min(left, x);
                right = Mathf.Max(right, x);
                near = Mathf.Min(near, z);
                far = Mathf.Max(far, z);
            }

            if (near > WallReach || far < -WallReach)
            {
                return false;
            }

            float overlap = Mathf.Min(right, width) - Mathf.Max(left, 0f);
            return overlap >= Mathf.Min(MinOverlap, width * 0.5f) && left <= m_Settings.BlockerGap &&
                   width - right <= m_Settings.BlockerGap;
        }

        private static bool CrossesBlocker(IPassageBlocker blocker, Vector3 from, Vector3 to, bool isFirst)
        {
            var a = blocker.Root.InverseTransformPoint(from);
            var b = blocker.Root.InverseTransformPoint(to);

            if (Mathf.Abs(a.y) > SameFloorHeight && Mathf.Abs(b.y) > SameFloorHeight)
            {
                return false;
            }

            var box = blocker.Footprint;
            box.Expand(new Vector3(BodyRadius * 2f, 0f, BodyRadius * 2f));
            a.y = box.center.y;
            b.y = box.center.y;

            // Уже вплотную к креслу: от него отойти можно.
            if (isFirst && box.Contains(a))
            {
                return false;
            }

            var step = b - a;
            float length = step.magnitude;
            return length > 0.001f && box.IntersectRay(new Ray(a, step), out float hit) && hit <= length;
        }

        private bool CrossesClosedPassage(Vector3 from, Vector3 to)
        {
            if (ClosedMask == 0)
            {
                return false;
            }

            var a = ToFloor(from);
            var b = ToFloor(to);

            for (int i = 0; i < m_Passages.Count; i++)
            {
                if ((ClosedMask & (1 << i)) != 0 && AreCrossed(a, b, m_Passages[i].From, m_Passages[i].To))
                {
                    return true;
                }
            }

            return false;
        }

        private Vector2 ToFloor(Vector3 point)
        {
            var local = m_Settings.RouteSpace.InverseTransformPoint(point);
            return new Vector2(local.x, local.z);
        }

        private static bool AreCrossed(Vector2 a, Vector2 b, Vector2 c, Vector2 d)
        {
            return Side(a, b, c) * Side(a, b, d) < 0f && Side(c, d, a) * Side(c, d, b) < 0f;
        }

        // Знак - с какой стороны от прямой from-to лежит точка.
        private static float Side(Vector2 from, Vector2 to, Vector2 point)
        {
            return (to.x - from.x) * (point.y - from.y) - (to.y - from.y) * (point.x - from.x);
        }
    }
}
