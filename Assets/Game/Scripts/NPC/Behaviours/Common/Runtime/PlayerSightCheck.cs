using System;
using Game.Scripts.NPC.Runtime.Interfaces;
using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.Common
{
    /// <summary>
    /// Проверка "игрок видит бота": голова или грудь бота в кадре камеры игрока (главная камера - глаза игрока) и луч от
    /// камеры до неё ничем не загорожен (свои коллайдеры бота, тело игрока и триггеры не в счёт). Так бот исчезает, только
    /// когда игрок этого не видит (HoleFace уходит за угол).
    /// </summary>
    public class PlayerSightCheck : INpcPlayerCheck
    {
        private static readonly RaycastHit[] s_Hits = new RaycastHit[16];

        private readonly Transform m_Self;
        private readonly float m_Height;
        private readonly Func<Transform> m_Player;

        /// <param name="self">Бот.</param>
        /// <param name="height">Рост бота, м: голова - на этой высоте над его корнем, грудь - на 0,6 от неё.</param>
        /// <param name="player">Игрок (его тело обзор не загораживает).</param>
        public PlayerSightCheck(Transform self, float height, Func<Transform> player)
        {
            m_Self = self;
            m_Height = height;
            m_Player = player;
        }

        public bool IsMet
        {
            get
            {
                var position = m_Self.position;
                var player = m_Player?.Invoke();
                return CanPlayerSee(position + Vector3.up * m_Height, m_Self, player)
                       || CanPlayerSee(position + Vector3.up * (m_Height * 0.6f), m_Self, player);
            }
        }

        /// <summary>
        /// Точка в кадре камеры игрока и не загорожена. ignore - объект (с детьми), который обзор не загораживает
        /// (сам бот); player - тело игрока. Камеры нет - false.
        /// </summary>
        public static bool CanPlayerSee(Vector3 point, Transform ignore, Transform player)
        {
            var camera = Camera.main;

            if (camera == null)
            {
                return false;
            }

            var viewport = camera.WorldToViewportPoint(point);

            if (viewport.z <= 0f || viewport.x < 0f || viewport.x > 1f || viewport.y < 0f || viewport.y > 1f)
            {
                return false;
            }

            return HasClearLine(camera.transform.position, point, ignore, player);
        }

        /// <summary>
        /// Точка загорожена от глаз игрока (стеной, шкафом), куда бы он ни смотрел: так бот прячется за угол, а не за спину
        /// игроку. ignore и player - как в CanPlayerSee. Камеры нет - true.
        /// </summary>
        public static bool IsHiddenFromPlayer(Vector3 point, Transform ignore, Transform player)
        {
            var camera = Camera.main;
            return camera == null || !HasClearLine(camera.transform.position, point, ignore, player);
        }

        private static bool HasClearLine(Vector3 eye, Vector3 point, Transform ignore, Transform player)
        {
            var toPoint = point - eye;
            float length = toPoint.magnitude;

            if (length < 0.01f)
            {
                return true;
            }

            int count = Physics.RaycastNonAlloc(eye, toPoint / length, s_Hits, length, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);

            for (int i = 0; i < count; i++)
            {
                var hit = s_Hits[i].transform;

                if ((ignore != null && hit.IsChildOf(ignore)) || (player != null && hit.IsChildOf(player)))
                {
                    continue;
                }

                return false;
            }

            return true;
        }
    }
}
