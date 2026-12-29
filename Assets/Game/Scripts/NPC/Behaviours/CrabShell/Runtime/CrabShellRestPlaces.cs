using System.Collections.Generic;
using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.CrabShell
{
    /// <summary>
    /// Где CrabShell ложится глыбой: место, где он стоит в сцене, и точки лёжки из инспектора (положение и синяя ось - куда
    /// смотрит голова). Потеряв игрока, идёт на случайное из них, но не туда, где лежал в прошлый раз.
    /// </summary>
    public sealed class CrabShellRestPlaces
    {
        private readonly List<Transform> m_Points = new();
        private readonly Vector3 m_StartPosition;
        private readonly Quaternion m_StartRotation;
        // Где лежал в прошлый раз: -1 - место в сцене, иначе номер точки.
        private int m_Current = -1;

        public CrabShellRestPlaces(IReadOnlyList<Transform> points, Transform self)
        {
            m_StartPosition = self.position;
            m_StartRotation = self.rotation;

            if (points == null)
            {
                return;
            }

            for (int i = 0; i < points.Count; i++)
            {
                if (points[i] != null)
                {
                    m_Points.Add(points[i]);
                }
            }
        }

        /// <summary>Первая лёжка после появления: лежит, где стоит в сцене, сразу глыбой.</summary>
        public bool IsFirst { get; private set; } = true;

        /// <summary>Сколько мест всего (с местом в сцене).</summary>
        public int Count => m_Points.Count + 1;

        /// <summary>Следующее место: случайное, кроме прошлого.</summary>
        public void PickNext(out Vector3 position, out Quaternion rotation, out string name)
        {
            IsFirst = false;
            int next = -1;

            if (m_Points.Count > 0)
            {
                // Места: -1 (в сцене) и 0..Count-1, прошлое пропускается: случайное из остальных Count.
                int choice = Random.Range(0, m_Points.Count);
                next = choice - 1 < m_Current ? choice - 1 : choice;
            }

            m_Current = next;

            if (next < 0)
            {
                position = m_StartPosition;
                rotation = m_StartRotation;
                name = "место в сцене";
                return;
            }

            var point = m_Points[next];
            position = point.position;
            rotation = Quaternion.Euler(0f, point.eulerAngles.y, 0f);
            name = point.name;
        }

        /// <summary>Лёг там, где появился (начало сцены).</summary>
        public void MarkFirstRest()
        {
            IsFirst = false;
            m_Current = -1;
        }
    }
}
