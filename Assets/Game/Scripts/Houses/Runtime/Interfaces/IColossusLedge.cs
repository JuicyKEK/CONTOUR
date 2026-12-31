using Game.Scripts.Houses.Runtime.Data;
using UnityEngine;

namespace Game.Scripts.Houses.Runtime.Interfaces
{
    /// <summary>
    /// Уступ на стене, где игрока достаёт рука колосса.
    /// </summary>
    public interface IColossusLedge
    {
        /// <summary>Первый уступ: здесь игроку дают больше времени.</summary>
        bool IsFirst { get; }

        /// <summary>Рука всегда приходит со стороны, заданной у уступа, а не с той, куда смотрит игрок.</summary>
        bool IsArmAngleFixed { get; }

        /// <summary>Куда бить, если ноги игрока в feet: точка на стене на height выше ног.</summary>
        ColossusTarget GetTarget(Vector3 feet, float height);
    }
}
