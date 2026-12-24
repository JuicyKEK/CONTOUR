using System;
using Game.Scripts.NPC.Runtime.Interfaces;
using Game.Scripts.Player.Runtime.Data;
using Game.Scripts.Player.Runtime.Interfaces;
using R3;
using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.Common
{
    /// <summary>
    /// Слух монстра: слышит шум игрока (IPlayerNoise), если до него по полу не дальше радиуса шума и он на том же этаже.
    /// Стены звук не глушат. Реагировать на услышанное решают состояния бота (INpcHearing, NpcPlayerCheckReaction).
    /// </summary>
    public sealed class NpcHearing : INpcHearing, IDisposable
    {
        // Сколько секунд услышанное ждёт ответа. Дольше - бот был занят, звук уже не свежий.
        private const float FreshSeconds = 0.25f;

        private readonly Transform m_Self;
        private readonly float m_MaxHeight;
        private readonly IDisposable m_Subscription;
        private Vector3 m_Place;
        private float m_HeardTime;
        private bool m_HasHeard;

        /// <param name="noise">Шум игрока. Null - бот ничего не слышит.</param>
        /// <param name="self">Бот.</param>
        /// <param name="maxHeight">Звук выше или ниже бота больше чем на столько метров - с другого этажа.</param>
        public NpcHearing(IPlayerNoise noise, Transform self, float maxHeight)
        {
            m_Self = self;
            m_MaxHeight = maxHeight;
            m_Subscription = noise?.Made.Subscribe(OnNoiseMade);
        }

        public bool TryHear(out Vector3 place)
        {
            place = m_Place;
            bool isFresh = m_HasHeard && Time.time - m_HeardTime <= FreshSeconds;
            m_HasHeard = false;
            return isFresh;
        }

        public void Dispose()
        {
            m_Subscription?.Dispose();
        }

        private void OnNoiseMade(PlayerNoise noise)
        {
            // Бот ни разу не включался - Unity не вызывает ему OnDestroy, и отписать его после выгрузки сцены некому.
            if (m_Self == null)
            {
                Dispose();
                return;
            }

            var offset = noise.Position - m_Self.position;

            if (Mathf.Abs(offset.y) > m_MaxHeight)
            {
                return;
            }

            offset.y = 0f;

            if (offset.sqrMagnitude > noise.Radius * noise.Radius)
            {
                return;
            }

            m_Place = noise.Position;
            m_HeardTime = Time.time;
            m_HasHeard = true;
        }
    }
}
