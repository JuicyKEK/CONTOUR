using System;
using UnityEngine;

namespace Game.Scripts.Wheelchair
{
    /// <summary>
    /// Игрок у ручек кресла-каталки: как его к ним подтягивает и насколько он может отвернуться (WheelchairPlayerHold).
    /// </summary>
    [Serializable]
    public class WheelchairHoldSettings
    {
        [Header("Как переезжает вид")]
        [Tooltip("За сколько секунд вид доезжает до ручек, если игрок стоял прямо за креслом.")]
        [Min(0.05f)] public float MinPullSeconds = 0.35f;
        [Tooltip("За сколько секунд - если издалека (Far Distance и дальше).")]
        [Min(0.05f)] public float MaxPullSeconds = 0.8f;
        [Tooltip("Откуда уже \"издалека\", м от глаз игрока до их места в начале клипа Grab.")]
        [Min(0.1f)] public float FarDistance = 1.5f;
        [Tooltip("За сколько секунд вид возвращается к ручкам, когда игрок их отпускает, глядя в сторону.")]
        [Min(0.05f)] public float ReleaseViewSeconds = 0.2f;

        [Header("Куда можно смотреть, пока катит")]
        [Tooltip("Влево и вправо от кресла, градусы.")]
        [Range(0f, 180f)] public float LookSide = 40f;
        [Tooltip("Вверх от горизонта, градусы.")]
        [Range(0f, 90f)] public float LookUp = 20f;
        [Tooltip("Вниз от горизонта, градусы.")]
        [Range(0f, 90f)] public float LookDown = 55f;
    }
}
