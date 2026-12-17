using System;
using Game.Scripts.NPC.Behaviours.Common;
using Game.Scripts.NPC.Runtime.Interfaces;
using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.Fearful
{
    /// <summary>
    /// Проверка "игрок видит бота" по его точкам - костям голов: хоть одна в кадре камеры игрока и не загорожена
    /// (PlayerSightCheck.CanPlayerSee). Так видно и монстра, который из-за угла высунул только головы. Точек нет - голова и
    /// грудь на высоте роста, как у PlayerSightCheck.
    /// </summary>
    public class PlayerSeesPointsCheck : INpcPlayerCheck
    {
        private readonly Transform m_Self;
        private readonly Transform[] m_Points;
        private readonly PlayerSightCheck m_Fallback;
        private readonly Func<Transform> m_Player;

        /// <param name="self">Бот (его коллайдеры обзор не загораживают).</param>
        /// <param name="points">Точки бота, которые должен увидеть игрок (кости голов).</param>
        /// <param name="height">Рост бота, м - если точек нет.</param>
        /// <param name="player">Игрок (его тело обзор не загораживает).</param>
        public PlayerSeesPointsCheck(Transform self, Transform[] points, float height, Func<Transform> player)
        {
            m_Self = self;
            m_Points = points ?? Array.Empty<Transform>();
            m_Player = player;
            m_Fallback = new PlayerSightCheck(self, height, player);
        }

        public bool IsMet
        {
            get
            {
                var player = m_Player?.Invoke();
                bool hasPoints = false;

                foreach (var point in m_Points)
                {
                    if (point == null)
                    {
                        continue;
                    }

                    hasPoints = true;

                    if (PlayerSightCheck.CanPlayerSee(point.position, m_Self, player))
                    {
                        return true;
                    }
                }

                return !hasPoints && m_Fallback.IsMet;
            }
        }
    }
}
