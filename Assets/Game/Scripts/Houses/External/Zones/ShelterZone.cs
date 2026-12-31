using UnityEngine;

namespace Game.Scripts.Houses.Zones
{
    /// <summary>
    /// Укрытие от руки колосса: впадина в стене или этаж. Пока ноги игрока здесь, удар его не достаёт и время на уступе не
    /// идёт. Важнее уступа: где они заходят друг на друга - игрок в укрытии.
    /// </summary>
    public class ShelterZone : HousesZone
    {
        [Tooltip("Это этаж, а не впадина: удар здесь слышен изнутри дома.")]
        [SerializeField] private bool m_IsIndoors;

        public bool IsIndoors => m_IsIndoors;
    }
}
