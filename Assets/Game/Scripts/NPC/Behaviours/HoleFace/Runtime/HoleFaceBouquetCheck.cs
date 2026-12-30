using Game.Scripts.Contracts;
using Game.Scripts.NPC.Behaviours.Common;
using Game.Scripts.NPC.Runtime.Interfaces;

namespace Game.Scripts.NPC.Behaviours.HoleFace
{
    /// <summary>
    /// Проверка HoleFace "игрок смотрит на букет" - одна на все его состояния: пока она проходит, бот не нападает. Прицел
    /// дрогнул, скользнул по краю полки или открылось окно подбора - взгляд считается ещё HoldSeconds.
    /// </summary>
    public sealed class HoleFaceBouquetCheck : INpcPlayerCheck
    {
        private readonly PlayerLooksAtItemCheck m_LooksAtBouquet;
        private readonly float m_HoldSeconds;
        private float m_HeldTime;

        public HoleFaceBouquetCheck(IPlayerItemGaze gaze, IItemCategory bouquets, float holdSeconds)
        {
            m_LooksAtBouquet = new PlayerLooksAtItemCheck(gaze, bouquets);
            m_HoldSeconds = holdSeconds;
        }

        public bool IsMet => m_LooksAtBouquet.IsMet || m_HeldTime > 0f;

        /// <summary>Раз в кадр. Игра на паузе (окно подбора) - время стоит, взгляд держится.</summary>
        public void Tick(float deltaTime)
        {
            m_HeldTime = m_LooksAtBouquet.IsMet ? m_HoldSeconds : m_HeldTime - deltaTime;
        }

        public void Reset()
        {
            m_HeldTime = 0f;
        }
    }
}
