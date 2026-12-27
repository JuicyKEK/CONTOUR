using Game.Scripts.Contracts;
using Game.Scripts.NPC.Behaviours.Common;
using Game.Scripts.NPC.Runtime.Interfaces;
using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.HoleFace
{
    /// <summary>
    /// Проверка HoleFace "игрок смотрит на букет", где один и тот же букет не спасает дважды подряд: букет, увидев взгляд на
    /// который бот прошёл мимо, на следующей встрече не засчитывается - нужен другой. Помнит один, последний букет; сравнивает
    /// сам букет на полке, а не его вид.
    /// Встреча с букетом кончилась, когда игрок отвёл от него взгляд дольше чем на AwaySeconds; пока смотрит - букет спасает.
    /// </summary>
    public sealed class HoleFaceBouquetCheck : INpcPlayerCheck
    {
        private readonly IPlayerItemGaze m_Gaze;
        private readonly PlayerLooksAtItemCheck m_LooksAtBouquet;
        private readonly float m_AwaySeconds;
        private Transform m_Saved;
        private Transform m_Spent;
        private float m_AwayTime;

        public HoleFaceBouquetCheck(IPlayerItemGaze gaze, IItemCategory bouquets, float awaySeconds)
        {
            m_Gaze = gaze;
            m_LooksAtBouquet = new PlayerLooksAtItemCheck(gaze, bouquets);
            m_AwaySeconds = awaySeconds;
        }

        public bool IsMet => m_LooksAtBouquet.IsMet && (m_Spent == null || m_Gaze.GazedItem != m_Spent);

        /// <summary>Спокойный бот видит игрока и проходит мимо: спас тот букет, на который игрок сейчас смотрит.</summary>
        public void AcceptGazed()
        {
            if (!IsMet)
            {
                return;
            }

            m_Saved = m_Gaze.GazedItem;
            m_Spent = null;
            m_AwayTime = 0f;
        }

        public void Tick(float deltaTime)
        {
            // Букет подобрали - его на полке больше нет.
            if (m_Saved == null)
            {
                return;
            }

            m_AwayTime = m_Gaze.GazedItem == m_Saved ? 0f : m_AwayTime + deltaTime;

            if (m_AwayTime < m_AwaySeconds)
            {
                return;
            }

            m_Spent = m_Saved;
            m_Saved = null;
        }

        public void Reset()
        {
            m_Saved = null;
            m_Spent = null;
        }
    }
}
