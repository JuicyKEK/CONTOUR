using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Scripts.SettingsMenu.Data
{
    /// <summary>
    /// Числа автоподбора графики: что предлагать игроку и как мерить.
    /// </summary>
    [Serializable]
    public class AutotuneConfig
    {
        [Tooltip("Сколько кадров в секунду может выбрать игрок.")]
        [SerializeField] private int[] m_TargetFrameRates = { 30, 60 };

        [SerializeField, Min(1)] private int m_DefaultTargetFrameRate = 60;

        [Tooltip("Запас: 0.15 - прогноз должен быть на 15% быстрее нужного.")]
        [SerializeField, Range(0f, 1f)] private float m_Margin = 0.15f;

        [Tooltip("Параметр, который уменьшается дальше, если не хватает и самого низкого уровня.")]
        [SerializeField] private RenderScaleParameter m_RenderScale;

        [Header("Замер одного уровня")]
        [Tooltip("Сколько кадров пропустить после смены графики.")]
        [SerializeField, Min(1)] private int m_WarmupFrames = 45;

        [Tooltip("...и сколько секунд: видеокарта поднимает частоту не сразу, до этого показания завышены.")]
        [SerializeField, Min(0f)] private float m_WarmupSeconds = 1.5f;

        [SerializeField, Min(1)] private int m_SampleFrames = 90;

        [Tooltip("На медленном компьютере замер заканчивается раньше: через столько секунд...")]
        [SerializeField, Min(0.1f)] private float m_MaxSampleSeconds = 4f;

        [Tooltip("...но не раньше, чем наберётся столько кадров.")]
        [SerializeField, Min(1)] private int m_MinSampleFrames = 15;

        public IReadOnlyList<int> TargetFrameRates => m_TargetFrameRates;
        public int DefaultTargetFrameRate => m_DefaultTargetFrameRate;
        public float Margin => m_Margin;
        public RenderScaleParameter RenderScale => m_RenderScale;
        public int WarmupFrames => m_WarmupFrames;
        public float WarmupSeconds => m_WarmupSeconds;
        public int SampleFrames => m_SampleFrames;
        public float MaxSampleSeconds => m_MaxSampleSeconds;
        public int MinSampleFrames => m_MinSampleFrames;
    }
}
