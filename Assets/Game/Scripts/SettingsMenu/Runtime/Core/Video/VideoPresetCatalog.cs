using System.Collections.Generic;
using Game.Scripts.SettingsMenu.Data;

namespace Game.Scripts.SettingsMenu.Core
{
    /// <summary>
    /// Общие уровни графики: какие уровни параметров в них входят и какому из них соответствует выбор игрока.
    /// </summary>
    public class VideoPresetCatalog
    {
        /// <summary>
        /// Параметры выбраны вручную и ни с одним общим уровнем не совпадают.
        /// </summary>
        public const int CustomIndex = -1;

        private readonly VideoSettingsConfig m_Config;

        public VideoPresetCatalog(VideoSettingsConfig config)
        {
            m_Config = config;
        }

        /// <summary>
        /// Номер самого высокого общего уровня - значений проекта.
        /// </summary>
        public int ProjectIndex => m_Config.Presets.Count - 1;

        public string GetTitle(int presetIndex)
        {
            return presetIndex == CustomIndex ? m_Config.CustomPresetTitle : m_Config.Presets[presetIndex].Title;
        }

        public int GetLevel(int presetIndex, VideoParameter parameter)
        {
            return presetIndex == ProjectIndex ? parameter.ProjectLevel : parameter.GetPresetLevel(presetIndex);
        }

        public List<VideoParameterValue> CreateValues(int presetIndex)
        {
            var values = new List<VideoParameterValue>();

            foreach (var parameter in m_Config.Parameters)
            {
                values.Add(new VideoParameterValue(parameter.Id, GetLevel(presetIndex, parameter)));
            }

            return values;
        }

        public int Find(IReadOnlyList<VideoParameterValue> values)
        {
            // С самого высокого: у проектного уровня приоритет, если общие уровни вдруг совпали.
            for (int i = ProjectIndex; i >= 0; i--)
            {
                if (IsMatch(i, values))
                {
                    return i;
                }
            }

            return CustomIndex;
        }

        /// <summary>
        /// Уровни параметров в порядке списка из настроек. Параметров, которых нет в values, - как в проекте.
        /// </summary>
        public List<VideoParameterValue> Normalize(IReadOnlyList<VideoParameterValue> values)
        {
            var normalized = new List<VideoParameterValue>();

            foreach (var parameter in m_Config.Parameters)
            {
                normalized.Add(new VideoParameterValue(parameter.Id, GetLevel(values, parameter)));
            }

            return normalized;
        }

        public static int GetLevel(IReadOnlyList<VideoParameterValue> values, VideoParameter parameter)
        {
            foreach (var value in values)
            {
                if (value.Id == parameter.Id)
                {
                    return parameter.ClampLevel(value.Level);
                }
            }

            return parameter.ProjectLevel;
        }

        private bool IsMatch(int presetIndex, IReadOnlyList<VideoParameterValue> values)
        {
            foreach (var parameter in m_Config.Parameters)
            {
                if (GetLevel(values, parameter) != GetLevel(presetIndex, parameter))
                {
                    return false;
                }
            }

            return true;
        }
    }
}
