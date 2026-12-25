using UnityEngine;

namespace Game.Scripts.Player.Runtime.Interfaces
{
    /// <summary>
    /// Объект, который игрок катит (<see cref="IPlayerPush"/>).
    /// </summary>
    public interface IPlayerPushTarget
    {
        /// <summary>
        /// Шаг за кадр: input - клавиши движения игрока (x - вправо, y - вперёд). Возвращает, где игроку теперь стоять.
        /// </summary>
        Vector3 PushStep(Vector2 input, float deltaTime);

        /// <summary>
        /// Игрок больше не двигает объект (отпустил, открыл панель, движение запретили) - объект стоит.
        /// </summary>
        void PushStopped();
    }
}
