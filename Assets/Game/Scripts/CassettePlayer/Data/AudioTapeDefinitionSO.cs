using Game.Scripts.Localization.Core;
using Game.Scripts.Localization.Data;
using UnityEngine;

namespace Game.Scripts.Instructions.Data
{
    /// <summary>
    /// Описание одной аудио-кассеты: уникальный ключ (для отслеживания "найдена/не найдена"),
    /// отображаемое имя (показывается в списке плеера, если кассета найдена) и запись,
    /// которая проигрывается при выборе кассеты в списке, - на каждом языке озвучки своя.
    /// </summary>
    [CreateAssetMenu(menuName = "Game/Instructions/Audio Tape", fileName = "AudioTape_")]
    public class AudioTapeDefinitionSO : ScriptableObject
    {
        [Tooltip("Уникальный ключ кассеты. Используется для хранения прогресса 'найдена/не найдена'.")]
        [SerializeField] private string m_TapeId;
        [Tooltip("Отображаемое имя кассеты в списке плеера (видно только если кассета найдена).")]
        [SerializeField] private string m_DisplayName;
        [Tooltip("Запись, которая проигрывается при выборе этой кассеты, на каждом языке озвучки.")]
        [SerializeField] private LocalizedAudioClip m_Voice;
        [Tooltip("Доступна ли кассета на старте")]
        [SerializeField] private bool m_OnStart;
        [Tooltip("Является ли данная кассета искаженной")]
        [SerializeField] private bool m_IsEvilCassette;

        public string TapeId => m_TapeId;
        public string DisplayName => m_DisplayName;

        /// <summary>
        /// Запись на выбранном сейчас языке озвучки.
        /// </summary>
        public AudioClip Clip => m_Voice.GetClip(Localizer.AudioLanguage.CurrentValue);

        public bool OnStart => m_OnStart;
        public bool IsEvilCassette => m_IsEvilCassette;
    }
}

