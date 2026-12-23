using System;
using Game.Scripts.NPC.Behaviours.Common;
using Game.Scripts.NPC.Runtime.Interfaces;
using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.Fearful
{
    /// <summary>
    /// Что пугливый монстр знает об игроке (обновляет модуль поведения каждый кадр). Игрок на другом этаже (по высоте
    /// дальше 2 м) - как будто его нет.
    ///  - игрок заметил его: видит (INpcPlayerCheck - головы в кадре и не загорожены) не дальше Notice Distance и не
    ///    меньше Notice Seconds подряд;
    ///  - игрок преследует его: видит или находится близко без преград;
    ///  - он видит игрока: от его голов до глаз игрока ничего не загораживает, не дальше Notice Distance (куда бы игрок
    ///    ни смотрел);
    ///  - сколько секунд подряд игрок его не преследует.
    /// </summary>
    public class FearfulSenses
    {
        // Игрок выше или ниже этого, м, - на другом этаже.
        private const float FloorHeight = 2f;

        private readonly INpcPlayerCheck m_PlayerSees;
        private readonly Transform m_Self;
        private readonly Transform[] m_Heads;
        private readonly float m_Height;
        private readonly Func<Transform> m_Player;
        private readonly float m_NoticeDistance;
        private readonly float m_NoticeSeconds;
        private readonly float m_ChaseDistance;
        private float m_SeenSeconds;

        /// <param name="playerSees">Игрок видит монстра (PlayerSeesPointsCheck).</param>
        /// <param name="self">Монстр.</param>
        /// <param name="heads">Его головы: откуда он смотрит. Пусто - точка на высоте роста.</param>
        /// <param name="height">Рост монстра, м.</param>
        /// <param name="player">Игрок.</param>
        public FearfulSenses(INpcPlayerCheck playerSees, Transform self, Transform[] heads, float height, Func<Transform> player,
            float noticeDistance, float noticeSeconds, float chaseDistance)
        {
            m_PlayerSees = playerSees;
            m_Self = self;
            m_Heads = heads ?? Array.Empty<Transform>();
            m_Height = height;
            m_Player = player;
            m_NoticeDistance = noticeDistance;
            m_NoticeSeconds = noticeSeconds;
            m_ChaseDistance = chaseDistance;
        }

        /// <summary>Игрок видит монстра сейчас (не дальше Notice Distance).</summary>
        public bool IsSeen { get; private set; }

        /// <summary>Игрок заметил монстра: видит его не меньше Notice Seconds подряд.</summary>
        public bool IsNoticed => IsSeen && m_SeenSeconds >= m_NoticeSeconds;

        /// <summary>Игрок преследует монстра: видит его или находится близко без преград.</summary>
        public bool IsChased { get; private set; }

        /// <summary>Монстр видит игрока: между ними ничего нет, не дальше Notice Distance.</summary>
        public bool CanSeePlayer { get; private set; }

        /// <summary>Сколько секунд подряд игрок монстра не преследует.</summary>
        public float NotChasedSeconds { get; private set; }

        /// <summary>Расстояние до игрока по полу, м (игрока нет или он на другом этаже - бесконечность).</summary>
        public float PlayerDistance { get; private set; } = float.MaxValue;

        public bool OnSameFloor => PlayerDistance < float.MaxValue;

        public void Tick(float deltaTime)
        {
            var player = m_Player?.Invoke();
            PlayerDistance = GetDistance(player);

            if (PlayerDistance > m_NoticeDistance)
            {
                IsSeen = false;
                CanSeePlayer = false;
            }
            else
            {
                IsSeen = m_PlayerSees.IsMet;
                CanSeePlayer = IsSeen || HasClearLine(player);
            }

            m_SeenSeconds = IsSeen ? m_SeenSeconds + deltaTime : 0f;
            IsChased = IsSeen || (CanSeePlayer && PlayerDistance <= m_ChaseDistance);
            NotChasedSeconds = IsChased || !OnSameFloor ? 0f : NotChasedSeconds + deltaTime;
        }

        /// <summary>Отсчёт "не преследует" - заново (монстр только что выбрал, куда идти).</summary>
        public void ResetNotChased()
        {
            NotChasedSeconds = 0f;
        }

        private float GetDistance(Transform player)
        {
            if (player == null)
            {
                return float.MaxValue;
            }

            var offset = player.position - m_Self.position;

            if (Mathf.Abs(offset.y) > FloorHeight)
            {
                return float.MaxValue;
            }

            offset.y = 0f;
            return offset.magnitude;
        }

        private bool HasClearLine(Transform player)
        {
            bool hasHeads = false;

            foreach (var head in m_Heads)
            {
                if (head == null)
                {
                    continue;
                }

                hasHeads = true;

                if (!PlayerSightCheck.IsHiddenFromPlayer(head.position, m_Self, player))
                {
                    return true;
                }
            }

            return !hasHeads && !PlayerSightCheck.IsHiddenFromPlayer(m_Self.position + Vector3.up * m_Height, m_Self, player);
        }
    }
}
