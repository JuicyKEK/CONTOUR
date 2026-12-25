using System;
using Game.Scripts.SettingsMenu.Core;
using UnityEngine;

namespace Game.Scripts.SettingsMenu.Data
{
    /// <summary>
    /// Параметр графики: строка во вкладке "Видео" и то, что она меняет. Самый высокий уровень не меняет ничего - остаются
    /// значения проекта, поэтому числа проекта здесь не повторяются.
    /// </summary>
    public abstract class VideoParameter : ScriptableObject
    {
        [Tooltip("Ключ в файле настроек игрока. Если его поменять, сохранённый выбор игрока сбросится.")]
        [SerializeField] private string m_Id;

        [Tooltip("Название строки в окне.")]
        [SerializeField] private string m_Title;

        [Tooltip("Название самого высокого уровня (значения проекта).")]
        [SerializeField] private string m_ProjectLevelTitle = "Максимальное";

        [Tooltip("Номер уровня (с нуля) в каждом общем уровне по порядку: Низкое, Среднее, Высокое. " +
                 "Если числа нет - самый высокий.")]
        [SerializeField] private int[] m_PresetLevels = Array.Empty<int>();

        public string Id => m_Id;
        public string Title => m_Title;

        /// <summary>
        /// Номер самого высокого уровня - значения проекта.
        /// </summary>
        public int ProjectLevel => LoweredLevelCount;

        protected abstract int LoweredLevelCount { get; }

        public string GetLevelTitle(int level)
        {
            return level < ProjectLevel ? GetLoweredLevelTitle(level) : m_ProjectLevelTitle;
        }

        public int GetPresetLevel(int presetIndex)
        {
            return presetIndex < m_PresetLevels.Length ? ClampLevel(m_PresetLevels[presetIndex]) : ProjectLevel;
        }

        public int ClampLevel(int level)
        {
            return Mathf.Clamp(level, 0, ProjectLevel);
        }

        public void Apply(int level, IVideoQualityTarget target)
        {
            if (level < ProjectLevel)
            {
                ApplyLoweredLevel(ClampLevel(level), target);
            }
        }

        protected abstract string GetLoweredLevelTitle(int level);

        protected abstract void ApplyLoweredLevel(int level, IVideoQualityTarget target);
    }

    /// <summary>
    /// Параметр, у каждого уровня которого свой набор чисел.
    /// </summary>
    public abstract class VideoParameter<TLevel> : VideoParameter where TLevel : VideoParameterLevel
    {
        [Tooltip("Уровни ниже проектного, от самого лёгкого.")]
        [SerializeField] private TLevel[] m_Levels = Array.Empty<TLevel>();

        protected override int LoweredLevelCount => m_Levels.Length;

        protected override string GetLoweredLevelTitle(int level)
        {
            return m_Levels[level].Title;
        }

        protected override void ApplyLoweredLevel(int level, IVideoQualityTarget target)
        {
            ApplyLevel(m_Levels[level], target);
        }

        protected abstract void ApplyLevel(TLevel level, IVideoQualityTarget target);
    }

    [Serializable]
    public abstract class VideoParameterLevel
    {
        [SerializeField] private string m_Title;

        public string Title => m_Title;
    }
}
