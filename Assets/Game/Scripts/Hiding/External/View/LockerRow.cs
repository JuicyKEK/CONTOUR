using System.Collections.Generic;
using UnityEngine;

namespace Game.Scripts.Hiding.External.View
{
    /// <summary>
    /// Ряд шкафов: вешается на общий родитель шкафов, стоящих рядом (Lockers_&lt;Комната&gt;). Монстр осматривает шкафы ряда
    /// по очереди, подходя к точке перед каждым (красные круги в сцене, их место - в настройках шкафа). Без этого
    /// компонента ряд всё равно определяется по общему родителю, он нужен, чтобы видеть точки подхода в сцене.
    /// </summary>
    public class LockerRow : MonoBehaviour
    {
        private readonly List<BasementLocker> m_Lockers = new();

        /// <summary>Шкафы ряда (дети этого объекта).</summary>
        public IReadOnlyList<BasementLocker> Lockers
        {
            get
            {
                if (m_Lockers.Count == 0)
                {
                    GetComponentsInChildren(true, m_Lockers);
                }

                return m_Lockers;
            }
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(1f, 0.3f, 0.2f, 0.8f);

            foreach (var locker in GetComponentsInChildren<BasementLocker>())
            {
                var point = locker.MonsterPoint;
                Gizmos.DrawWireSphere(point + Vector3.up * 0.05f, 0.2f);
                Gizmos.DrawLine(point + Vector3.up * 0.05f, point + Vector3.up * 0.05f - locker.transform.forward * 0.5f);
            }
        }
    }
}
