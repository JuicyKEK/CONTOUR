using UnityEngine;

namespace Game.Scripts.Contracts
{
    /// <summary>
    /// То, чем игрок загораживает проход (кресло-каталка): пугливый монстр мимо него в проёме не бежит.
    /// </summary>
    public interface IPassageBlocker
    {
        /// <summary>
        /// Предмет на месте и загораживает проход.
        /// </summary>
        bool IsBlocking { get; }

        /// <summary>
        /// Корень предмета: где он стоит и куда повёрнут.
        /// </summary>
        Transform Root { get; }

        /// <summary>
        /// Сколько места он занимает, в осях корня.
        /// </summary>
        Bounds Footprint { get; }
    }
}
