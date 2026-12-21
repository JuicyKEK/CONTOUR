using UnityEngine;

namespace Game.Scripts.NPC.Runtime.Controllers
{
    /// <summary>
    /// Линия верха стеллажа для охоты поверху (NpcShelfHuntState): от этой точки вперёд (ось Z объекта, по горизонтали) на
    /// Length метров, на высоте объекта - там стоит корень бота, когда он бежит по этому ряду. Перелёты между линиями
    /// бот находит сам (NpcShelfNetwork): с любой точки линии на ближайшую точку другой, если до неё не дальше его прыжка.
    /// </summary>
    public class NpcShelfLane : MonoBehaviour
    {
        [Tooltip("Длина линии (м) - вперёд по оси Z объекта.")]
        [SerializeField, Min(0f)] private float m_Length = 4f;

        public float Length => m_Length;

        /// <summary>Начало линии в мире.</summary>
        public Vector3 StartPosition => transform.position;

        /// <summary>Конец линии в мире (на той же высоте).</summary>
        public Vector3 EndPosition => transform.position + Forward * m_Length;

        private Vector3 Forward
        {
            get
            {
                var forward = transform.forward;
                forward.y = 0f;
                return forward.sqrMagnitude > 0.0001f ? forward.normalized : Vector3.forward;
            }
        }

        private void OnDrawGizmosSelected()
        {
            var start = StartPosition;
            var end = EndPosition;
            Gizmos.color = new Color(0.9f, 0.3f, 0.9f);
            Gizmos.DrawLine(start, end);
            Gizmos.DrawWireSphere(start, 0.1f);
            Gizmos.DrawWireSphere(end, 0.15f);
        }
    }
}
