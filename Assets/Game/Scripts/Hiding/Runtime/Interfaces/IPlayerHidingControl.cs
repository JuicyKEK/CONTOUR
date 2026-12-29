using UnityEngine;

namespace Game.Scripts.Hiding.Runtime.Interfaces
{
    /// <summary>
    /// Игрок и шкафы: залезть, вылезти, вытащить (монстр нашёл). Даёт PlayerHidingController (объект сцены подвала).
    /// </summary>
    public interface IPlayerHidingControl
    {
        /// <summary>Шкаф, в котором игрок (залезает, сидит или вылезает); null - не в шкафу.</summary>
        IHidingLocker Locker { get; }

        /// <summary>Игрок залезает, вылезает или его вытаскивают (управление у шкафа).</summary>
        bool IsMoving { get; }

        /// <summary>Нажали E на дверце шкафа: снаружи - залезть, изнутри - вылезти.</summary>
        void Toggle(IHidingLocker locker);

        /// <summary>
        /// Монстр открыл шкаф с игроком: игрок больше не спрятан, ограничения взгляда сняты, поимка шкафа (если шёл
        /// переход) отпущена - дальше игрока хватает монстр.
        /// </summary>
        void PullOut();

        /// <summary>
        /// Монстр вытаскивает игрока из шкафа к себе: вид за seconds переезжает к ногам feet (на высоте глаз) с поворотом
        /// rotation, тело - следом сквозь корпус шкафа. Пока тащат, IsMoving; потом игрок отпущен и не спрятан - его хватает
        /// монстр (убийство). Работает, только когда игрок в шкафу.
        /// </summary>
        void PullOut(Vector3 feet, Quaternion rotation, float seconds);
    }
}
