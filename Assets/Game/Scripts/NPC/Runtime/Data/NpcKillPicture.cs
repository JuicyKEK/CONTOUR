using System;
using UnityEngine;

namespace Game.Scripts.NPC.Runtime.Data
{
    /// <summary>
    /// Картинка, которая на миг мелькает во весь экран по ходу анимации убийства (NpcKillClip) поверх затемнения.
    /// Показывает её NpcScreenFade, из нескольких выбирает NpcKillPicturePicker.
    /// </summary>
    [Serializable]
    public struct NpcKillPicture
    {
        private const float AppearSeconds = 0.05f;

        [Tooltip("Картинка. Экран другой формы - лишнее обрезается по краям. Пусто - картинки нет.")]
        public Texture2D Texture;

        [Tooltip("Ещё картинки: при каждом убийстве берётся случайная из всех, не та, что в прошлый раз. Пусто - всегда одна.")]
        public Texture2D[] MoreTextures;

        [Tooltip("С какой секунды анимации видна. После FadeAt экран остаётся чёрным ещё столько, сколько темнеет перед " +
                 "загрузкой (Kill Fade Duration у NpcController), - картинка должна успеть до его конца.")]
        [Min(0f)] public float StartTime;

        [Tooltip("Сколько секунд видна: появляется почти сразу, вторую половину гаснет.")]
        [Min(0f)] public float Duration;

        [Tooltip("Яркость: 1 - как в файле, 0 - чёрная.")]
        [Range(0f, 1f)] public float Brightness;

        public bool IsSet => Texture != null && Duration > 0f;
        public float EndTime => StartTime + Duration;

        /// <summary>Непрозрачность картинки на секунде time анимации.</summary>
        public float GetAlpha(float time)
        {
            float shown = time - StartTime;

            if (!IsSet || shown <= 0f || shown >= Duration)
            {
                return 0f;
            }

            float half = Duration * 0.5f;
            return Mathf.Min(shown / Mathf.Min(AppearSeconds, half), (Duration - shown) / half, 1f);
        }
    }
}
