using UnityEngine;

namespace Game.Scripts.Basement.Runtime.Interfaces
{
    /// <summary>
    /// Кто идёт по воде, кроме игрока: вода расступается перед телом и смыкается за ним. Даёт WaterSurfaceController.
    /// </summary>
    public interface IWaterBodies
    {
        /// <summary>
        /// Тело в воде. Сообщать каждый кадр, пока оно здесь: замолчало - вода его забыла. Вдали от игрока, на сухом полу и
        /// когда идущих слишком много, ничего не происходит.
        /// </summary>
        /// <param name="body">Корень тела: стоит на полу.</param>
        void Wade(Transform body);
    }
}
