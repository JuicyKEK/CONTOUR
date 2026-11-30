using UnityEngine;

namespace Game.Scripts.Player.Runtime.Interfaces
{
    /// <summary>
    /// Смещение камеры игрока поверх обычного взгляда - для анимаций камеры, которые задаёт сам объект взаимодействия
    /// (например голова поворачивается, когда толкают стеллаж плечом). Обычное управление камерой не трогается;
    /// ResetOffset - всё обратно в ноль.
    /// </summary>
    public interface IPlayerCameraOffset
    {
        /// <summary>
        /// Поворот, градусы: x - наклон взгляда (больше нуля - вниз), y - влево/вправо (больше нуля - вправо),
        /// z - наклон головы (больше нуля - к левому плечу).
        /// </summary>
        Vector3 RotationOffset { get; set; }

        /// <summary>Сдвиг камеры в её осях, м (z - вперёд).</summary>
        Vector3 PositionOffset { get; set; }

        void ResetOffset();
    }
}
