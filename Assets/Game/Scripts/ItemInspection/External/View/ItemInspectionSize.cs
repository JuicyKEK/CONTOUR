using UnityEngine;

namespace Game.Scripts.ItemInspection.View
{
    /// <summary>
    /// Насколько крупно показать этот предмет в окне осмотра (<see cref="IItemInspectionSizeSource"/>). Вешается на тот же
    /// объект, что и InspectOnFirstPickup.
    /// </summary>
    [DisallowMultipleComponent]
    public class ItemInspectionSize : MonoBehaviour, IItemInspectionSizeSource
    {
        [Tooltip("Какую часть высоты экрана занимает предмет (по описанной вокруг него сфере). 0 - общий размер " +
                 "(Screen Size у ItemInspectionController).")]
        [SerializeField, Range(0f, 0.95f)] private float m_ScreenSize;
        [Tooltip("На сколько поднять предмет выше, чем стоят остальные, доля высоты экрана (крупный предмет иначе " +
                 "закроет своё название). 0 - там же, где все.")]
        [SerializeField, Range(-0.3f, 0.3f)] private float m_ScreenOffsetY;

        public float ScreenSize => m_ScreenSize;
        public float ScreenOffsetY => m_ScreenOffsetY;
    }
}
