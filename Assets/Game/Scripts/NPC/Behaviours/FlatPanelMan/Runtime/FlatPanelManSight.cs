using System;
using Game.Scripts.NPC.Behaviours.Common;
using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.FlatPanelMan
{
    /// <summary>
    /// Видит ли игрок FlatPanelMan: в кадре и ничем не загорожена хотя бы одна точка тела. И сколько секунд уже не видит.
    /// </summary>
    public sealed class FlatPanelManSight
    {
        private readonly Transform m_Self;
        private readonly Func<Transform> m_Player;
        // В осях тела; сначала те, что видны чаще.
        private readonly Vector3[] m_Points;

        public FlatPanelManSight(Transform self, FlatPanelManSettingsSO settings, Func<Transform> player)
        {
            m_Self = self;
            m_Player = player;
            float height = settings.BodyHeight;
            float width = settings.BodyHalfWidth;

            m_Points = new[]
            {
                new Vector3(0f, height * 0.6f, 0f),
                new Vector3(0f, height, 0f),
                new Vector3(-width, height * 0.75f, 0f),
                new Vector3(width, height * 0.75f, 0f),
                new Vector3(-width * 0.5f, height * 0.2f, 0f),
                new Vector3(width * 0.5f, height * 0.2f, 0f)
            };
        }

        /// <summary>Сколько секунд подряд игрок его не видит. 0 - видит сейчас.</summary>
        public float UnseenSeconds { get; private set; }

        public void Tick(float deltaTime)
        {
            UnseenSeconds = IsSeen() ? 0f : UnseenSeconds + deltaTime;
        }

        private bool IsSeen()
        {
            var player = m_Player();

            foreach (var point in m_Points)
            {
                if (PlayerSightCheck.CanPlayerSee(m_Self.position + m_Self.rotation * point, m_Self, player))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
