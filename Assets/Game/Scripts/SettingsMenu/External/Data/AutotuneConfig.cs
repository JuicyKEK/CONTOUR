using System;
using System.Collections.Generic;
using Game.Scripts.LocationScene.Runtime.Data;
using UnityEngine;

namespace Game.Scripts.SettingsMenu.Data
{
    /// <summary>
    /// Настройки автоподбора графики: что предлагать игроку, где и как мерить.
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

        [Header("Место замера")]
        [Tooltip("Локация с самым тяжёлым местом игры. На время подбора её сцена загружается поверх меню.")]
        [SerializeField] private LocationDefinitionSO m_Location;

        [Tooltip("Где у игрока глаза.")]
        [SerializeField] private Vector3 m_EyePosition;

        [Tooltip("Куда он смотрит, в градусах.")]
        [SerializeField] private Vector3 m_EyeRotation;

        [Tooltip("Такая же, как камера игрока в сцене ядра (GameCore, Main Camera): угол, дальность, постобработка, сглаживание.")]
        [SerializeField] private Camera m_CameraPrefab;

        [Header("Во сколько раз игра дороже замера")]
        [Tooltip("Для времени процессора: при замере скрипты и боты локации выключены.")]
        [SerializeField, Min(0.01f)] private float m_CpuFactor = 1f;

        [Tooltip("Для времени видеокарты.")]
        [SerializeField, Min(0.01f)] private float m_GpuFactor = 1f;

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
        public LocationDefinitionSO Location => m_Location;
        public Vector3 EyePosition => m_EyePosition;
        public Vector3 EyeRotation => m_EyeRotation;
        public Camera CameraPrefab => m_CameraPrefab;
        public float CpuFactor => m_CpuFactor;
        public float GpuFactor => m_GpuFactor;
        public int WarmupFrames => m_WarmupFrames;
        public float WarmupSeconds => m_WarmupSeconds;
        public int SampleFrames => m_SampleFrames;
        public float MaxSampleSeconds => m_MaxSampleSeconds;
        public int MinSampleFrames => m_MinSampleFrames;
    }
}
