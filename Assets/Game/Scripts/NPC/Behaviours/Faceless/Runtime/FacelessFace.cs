using System;
using Game.Scripts.NPC.Behaviours.Common;
using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.Faceless
{
    /// <summary>
    /// Лицо Faceless глазами игрока: смотрит ли на него игрок прямо сейчас (у середины экрана, повёрнуто к игроку, ничем не
    /// загорожено) и с какого расстояния.
    /// </summary>
    public sealed class FacelessFace
    {
        private readonly FacelessGazeSettingsSO m_Settings;
        private readonly Transform m_Self;
        private readonly Transform m_Face;
        private readonly Func<Transform> m_Player;

        /// <param name="self">Монстр: его коллайдеры лицо не загораживают.</param>
        /// <param name="face">Точка лица на кости головы, ось Z - куда оно смотрит.</param>
        public FacelessFace(FacelessGazeSettingsSO settings, Transform self, Transform face, Func<Transform> player)
        {
            m_Settings = settings;
            m_Self = self;
            m_Face = face;
            m_Player = player;
        }

        public bool IsWatched(out float distance)
        {
            distance = float.MaxValue;
            var camera = Camera.main;

            if (camera == null)
            {
                return false;
            }

            var eye = camera.transform;
            var toFace = m_Face.position - eye.position;
            distance = toFace.magnitude;
            float screenAngle = Vector3.Angle(eye.forward, toFace);
            float faceTurn = Vector3.Angle(m_Face.forward, -toFace);

            // Луч - последним: он дороже углов.
            return m_Settings.IsFaceInGaze(distance, screenAngle, faceTurn)
                   && PlayerSightCheck.CanPlayerSee(m_Face.position, m_Self, m_Player());
        }
    }
}
