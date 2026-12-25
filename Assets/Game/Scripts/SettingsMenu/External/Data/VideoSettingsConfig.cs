using System.Collections.Generic;
using UnityEngine;

namespace Game.Scripts.SettingsMenu.Data
{
    /// <summary>
    /// Что показывает вкладка "Видео". Новый параметр графики - новый наследник <see cref="VideoParameter"/>, его ассет
    /// и строка в списке параметров: окно, сохранение и автоподбор берут их отсюда.
    /// </summary>
    [CreateAssetMenu(fileName = "VideoSettingsConfig", menuName = "Game/Settings/Video")]
    public class VideoSettingsConfig : ScriptableObject
    {
        [Header("Графика")]
        [SerializeField] private VideoParameter[] m_Parameters;

        [Tooltip("От самого лёгкого к самому тяжёлому. Последний - всегда значения проекта, он же стандартный.")]
        [SerializeField] private VideoPreset[] m_Presets;

        [Tooltip("Что писать, когда параметры выбраны вручную.")]
        [SerializeField] private string m_CustomPresetTitle = "Своё";

        [Header("Экран")]
        [Tooltip("Первый - стандартный.")]
        [SerializeField] private WindowModeOption[] m_WindowModes;

        [Tooltip("Разрешения для монитора, на котором игры сейчас нет: их список Unity отдаёт только для текущего. " +
                 "Показываются те, что помещаются в монитор.")]
        [SerializeField] private Vector2Int[] m_CommonResolutions;

        [Header("Частота кадров")]
        [Tooltip("0 - без ограничения.")]
        [SerializeField] private int[] m_FrameRateLimits = { 30, 60, 75, 120, 144, 0 };

        [SerializeField, Min(0)] private int m_DefaultFrameRateLimit = 60;

        [Header("Автоподбор")]
        [SerializeField] private AutotuneConfig m_Autotune;

        public IReadOnlyList<VideoParameter> Parameters => m_Parameters;
        public IReadOnlyList<VideoPreset> Presets => m_Presets;
        public string CustomPresetTitle => m_CustomPresetTitle;
        public IReadOnlyList<WindowModeOption> WindowModes => m_WindowModes;
        public IReadOnlyList<Vector2Int> CommonResolutions => m_CommonResolutions;
        public IReadOnlyList<int> FrameRateLimits => m_FrameRateLimits;
        public int DefaultFrameRateLimit => m_DefaultFrameRateLimit;
        public AutotuneConfig Autotune => m_Autotune;
    }
}
