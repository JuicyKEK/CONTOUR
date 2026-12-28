using System;
using UnityEngine;

namespace Game.Scripts.NPC.Runtime.Data
{
    /// <summary>
    /// Бросок оторванной головы игрока в анимации убийства: с From Seconds кость глаз игрока летит по дуге, катится по полу и к
    /// To Seconds замирает. В клипе путь один, а место у бота каждый раз разное: SellerHeadThrowView на месте поворачивает этот
    /// путь вокруг точки броска или укорачивает его, чтобы голова не вошла в стену или стеллаж.
    /// </summary>
    [Serializable]
    public struct NpcKillHeadThrow
    {
        [Tooltip("Анимация убийства - та же, что в списке Kill Clips профиля.")]
        [NpcClipPreview] public AnimationClip Clip;

        [Tooltip("Секунда анимации, когда голова выпущена из рук. До неё ничего не меняется.")]
        [Min(0f)] public float FromSeconds;

        [Tooltip("Секунда анимации, когда голова остановилась. Не больше From Seconds - запись не действует.")]
        [Min(0f)] public float ToSeconds;

        [Tooltip("Где глаз остановился от точки броска, в осях корня бота (м игры, уже с масштабом охоты; x - вбок, вправо от " +
                 "бота, y - вперёд). По нему проверяется путь.")]
        public Vector2 EndOffset;

        [Tooltip("Радиус шара (м), которым проверяется путь: у пола и на высоте броска.")]
        [Min(0.01f)] public float Radius;

        [Tooltip("Прямой путь занят: на сколько градусов его можно повернуть в стороны (проверяется через 15 градусов).")]
        [Range(0f, 180f)] public float MaxTurn;

        [Tooltip("Сколько метров остаётся между шаром проверки и преградой.")]
        [Min(0f)] public float Margin;

        public bool IsSet => Clip != null && ToSeconds > FromSeconds;
    }
}
