using R3;
using UnityEngine;

namespace Game.Scripts.Basement.Runtime.Interfaces
{
    /// <summary>
    /// Смерть игрока от пара и кипятка: одна на сцену, струи только сообщают, что игрок в них попал. Даёт
    /// ScaldDeathController.
    /// </summary>
    public interface IScaldDeath
    {
        /// <summary>Игрока обваривает (до возврата к сохранению).</summary>
        ReadOnlyReactiveProperty<bool> IsScalding { get; }

        /// <summary>Где струя, которая его обварила.</summary>
        Vector3 Source { get; }

        /// <summary>
        /// Игрок в струе. Ничего не делает, если его уже обварило или схватил кто-то другой.
        /// </summary>
        void Scald(Vector3 source);
    }
}
