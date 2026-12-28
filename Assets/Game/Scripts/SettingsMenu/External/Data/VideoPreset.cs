using System;
using UnityEngine;

namespace Game.Scripts.SettingsMenu.Data
{
    /// <summary>
    /// Общий уровень графики ("Низкое", "Среднее"...). Какие уровни параметров в него входят, записано в самих параметрах
    /// (<see cref="VideoParameter"/>).
    /// </summary>
    [Serializable]
    public class VideoPreset
    {
        [SerializeField] private string m_Title;

        public string Title => m_Title;
    }
}
