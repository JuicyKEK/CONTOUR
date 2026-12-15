using UnityEngine;

namespace Game.Scripts.ItemInspection
{
    /// <summary>
    /// Компонент на осматриваемом объекте, у модели которого есть своя анимация для осмотра (например,
    /// PickupAnimationView). Копия предмета перед камерой тогда не застывшая: она повторяет дерево модели и проигрывает
    /// этот клип по реальному времени. Нет такого компонента или клипа - копия неподвижна, как у любого другого предмета.
    /// </summary>
    public interface IItemInspectionAnimationSource
    {
        /// <summary>
        /// Animator модели предмета: копируется дерево его объекта.
        /// </summary>
        Animator ModelAnimator { get; }

        /// <summary>
        /// Поза покоя модели: по ней считаются размер и центр предмета при осмотре.
        /// </summary>
        ModelPose RestPose { get; }

        /// <summary>
        /// Что проигрывать при осмотре. null - анимации нет.
        /// </summary>
        AnimationClip InspectionClip { get; }

        /// <summary>
        /// С какой секунды клип повторяется, когда первый раз доиграл до конца. Не меньше длины клипа - не повторяется,
        /// остаётся последний кадр.
        /// </summary>
        float InspectionLoopFrom { get; }
    }
}
