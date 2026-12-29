using Game.Scripts.Contracts;
using UnityEngine;

namespace Game.Scripts.Hiding.External.View
{
    /// <summary>
    /// E на шкафу: передаёт нажатие шкафу (BasementLocker). Шкаф сам вешает его на свои коллайдеры - на корпус (снаружи)
    /// и на невидимую стенку у дверцы (изнутри), в префаб класть не нужно.
    /// </summary>
    public class BasementLockerDoor : MonoBehaviour, IInteraction
    {
        private BasementLocker m_Locker;

        public void Bind(BasementLocker locker)
        {
            m_Locker = locker;
        }

        public void Interact()
        {
            if (m_Locker != null)
            {
                m_Locker.Interact();
            }
        }
    }
}
