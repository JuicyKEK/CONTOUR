using System;
using Game.Scripts.SettingsMenu.Core;
using UnityEngine;

namespace Game.Scripts.SettingsMenu.Data
{
    [Serializable]
    public class TextureLevel : VideoParameterLevel
    {
        [Tooltip("Сколько раз уменьшить текстуры вдвое: 1 - половина, 2 - четверть.")]
        [SerializeField, Range(1, 3)] private int m_MipmapLimit = 1;

        public int MipmapLimit => m_MipmapLimit;
    }

    /// <summary>
    /// Чёткость текстур: сколько видеопамяти они занимают.
    /// </summary>
    [CreateAssetMenu(fileName = "Textures", menuName = "Game/Settings/Video Parameters/Textures")]
    public class TextureParameter : VideoParameter<TextureLevel>
    {
        protected override void ApplyLevel(TextureLevel level, IVideoQualityTarget target)
        {
            target.Override(nameof(QualitySettings.globalTextureMipmapLimit),
                () => QualitySettings.globalTextureMipmapLimit,
                value => QualitySettings.globalTextureMipmapLimit = value,
                level.MipmapLimit);
        }
    }
}
