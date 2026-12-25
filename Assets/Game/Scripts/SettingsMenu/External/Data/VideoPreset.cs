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

        [Header("Во сколько раз самое тяжёлое место игры дороже меню")]
        [Tooltip("Для времени процессора.")]
        [SerializeField, Min(0.01f)] private float m_CpuFactor = 1f;

        [Tooltip("Для времени видеокарты.")]
        [SerializeField, Min(0.01f)] private float m_GpuFactor = 1f;

        public string Title => m_Title;
        public float CpuFactor => m_CpuFactor;
        public float GpuFactor => m_GpuFactor;
    }
}
