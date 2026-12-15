using UnityEngine;

namespace Game.Scripts.ItemInspection
{
    /// <summary>
    /// Окно осмотра для предмета, который ведёт его сам (<see cref="IItemInspectionTakeover"/>).
    /// </summary>
    public interface IItemInspectionStage
    {
        /// <summary>
        /// Корень копии предмета перед камерой: его можно двигать, вращать и менять ему масштаб (1 - настоящий размер).
        /// </summary>
        Transform Item { get; }

        /// <summary>
        /// Камера осмотра: стоит там же, где глаза игрока.
        /// </summary>
        Camera Camera { get; }

        /// <summary>
        /// Секунда клипа осмотра (IItemInspectionAnimationSource), на которой сейчас копия. Клипа нет - 0.
        /// </summary>
        float ClipTime { get; }

        /// <summary>
        /// Объект копии, который повторяет объект модели предмета (например, кость). null - такого в копии нет.
        /// </summary>
        Transform FindCopy(Transform modelNode);

        /// <summary>
        /// Каким поворотом (относительно камеры) предмет встанет перед камерой. Зовётся из TryTakeOver: предмет
        /// развернётся, пока летит. Без этого он встанет так, как стоял относительно игрока.
        /// </summary>
        void SetViewRotation(Quaternion rotation);

        /// <summary>
        /// За captionDuration секунд убрать подпись и кнопки, за duration - размытие; предмет остаётся.
        /// </summary>
        void FadeOut(float captionDuration, float duration);
    }
}
