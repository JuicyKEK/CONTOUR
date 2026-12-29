using UnityEngine;

namespace Game.Scripts.Basement.Runtime.Interfaces
{
    /// <summary>
    /// Вода на полу локации: одна поверхность на сцену, на одной высоте. Кто ступил в воду, сообщает о шаге - вода пускает
    /// круг и брызги. Даёт WaterSurfaceController.
    /// </summary>
    public interface IWaterSurface
    {
        /// <summary>Высота поверхности воды в мире, м.</summary>
        float Level { get; }

        /// <summary>
        /// Шаг в воду. Точка выше поверхности (сухой пол) - ничего не происходит.
        /// </summary>
        /// <param name="position">Где ступили.</param>
        /// <param name="strength">Сила круга: 1 - обычный шаг человека, 0 - круга нет.</param>
        /// <param name="splash">Сколько брызг.</param>
        void Step(Vector3 position, float strength, int splash);
    }
}
