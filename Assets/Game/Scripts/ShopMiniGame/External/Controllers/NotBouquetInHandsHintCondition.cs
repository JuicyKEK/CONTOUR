using Game.Scripts.InteractionHints;
using UnityEngine;

namespace Game.Scripts.ShopMiniGame.Controllers
{
    /// <summary>
    /// Подсказка стола («положить нужно только букеты») видна, только если при нажатии E в руках был не букет или ничего:
    /// смотрит, что запомнил стол (IBouquetDeliveryPoint на этом же объекте). Руки после нажатия уже могут быть пустыми -
    /// стол забрал букет, - поэтому смотрим на запомненное, а не на руки.
    /// </summary>
    public class NotBouquetInHandsHintCondition : MonoBehaviour, IInteractionHintCondition
    {
        private IBouquetDeliveryPoint m_Point;

        public bool CanShowHint()
        {
            m_Point ??= GetComponent<IBouquetDeliveryPoint>();
            return m_Point != null && !m_Point.IsLastItemBouquet;
        }
    }
}
