using Game.Scripts.NPC.Runtime.Interfaces;
using Game.Scripts.Player.Runtime.Interfaces;
using Game.Scripts.ShopMiniGame;

namespace Game.Scripts.NPC.Behaviours.Common
{
    /// <summary>
    /// Проверка "игрок рассматривает предмет нужного рода" (HoleFace: смотрит на букет): прицел игрока сейчас на предмете
    /// из набора (IPlayerItemGaze - тот же луч и та же дальность, что у значка E; окно подбора не в счёт).
    /// </summary>
    public class PlayerLooksAtItemCheck : INpcPlayerCheck
    {
        private readonly IPlayerItemGaze m_Gaze;
        private readonly IItemCategory m_Items;

        public PlayerLooksAtItemCheck(IPlayerItemGaze gaze, IItemCategory items)
        {
            m_Gaze = gaze;
            m_Items = items;
        }

        public bool IsMet
        {
            get
            {
                string key = m_Gaze?.GazedItemKey.CurrentValue;
                return !string.IsNullOrEmpty(key) && m_Items != null && m_Items.Contains(key);
            }
        }
    }
}
