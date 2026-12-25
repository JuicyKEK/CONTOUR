using System;

namespace Game.Scripts.SettingsMenu.Data
{
    /// <summary>
    /// Выбранный уровень одного параметра графики (ключ - <see cref="VideoParameter.Id"/>).
    /// </summary>
    [Serializable]
    public class VideoParameterValue
    {
        public string Id;
        public int Level;

        public VideoParameterValue()
        {
        }

        public VideoParameterValue(string id, int level)
        {
            Id = id;
            Level = level;
        }
    }
}
