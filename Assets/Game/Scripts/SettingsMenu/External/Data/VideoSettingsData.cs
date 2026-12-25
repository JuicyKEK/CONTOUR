using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Scripts.SettingsMenu.Data
{
    /// <summary>
    /// Сохраняемые настройки видео: экран, частота кадров и уровни параметров графики.
    /// </summary>
    [Serializable]
    public class VideoSettingsData
    {
        public const int CurrentVersion = 1;

        public int Version = CurrentVersion;

        // Монитор ищется по названию, а номер нужен, когда подключены два одинаковых.
        public string DisplayName;
        public int DisplayIndex;

        public int Width;
        public int Height;
        public FullScreenMode WindowMode = FullScreenMode.FullScreenWindow;

        public bool VSync;

        /// <summary>
        /// 0 - без ограничения.
        /// </summary>
        public int FrameRateLimit;

        public List<VideoParameterValue> Parameters = new();

        public Vector2Int Resolution => new(Width, Height);

        public void SetResolution(Vector2Int resolution)
        {
            Width = resolution.x;
            Height = resolution.y;
        }

        public VideoSettingsData Clone()
        {
            return JsonUtility.FromJson<VideoSettingsData>(JsonUtility.ToJson(this));
        }
    }
}
