using UnityEngine;
using UnityEngine.Audio;

namespace Game.Scripts.SettingsMenu.Data
{
    /// <summary>
    /// Микшер игры и имена его открытых параметров громкости.
    /// </summary>
    [CreateAssetMenu(fileName = "AudioSettingsConfig", menuName = "Game/Settings/Audio")]
    public class AudioSettingsConfig : ScriptableObject
    {
        [SerializeField] private AudioMixer m_Mixer;

        [Header("Открытые параметры громкости в микшере")]
        [SerializeField] private string m_MasterParameter = "MasterVolume";
        [SerializeField] private string m_MusicParameter = "MusicVolume";
        [SerializeField] private string m_SfxParameter = "SfxVolume";

        [Header("Стандартная громкость")]
        [SerializeField, Range(0f, 1f)] private float m_DefaultMasterVolume = 1f;
        [SerializeField, Range(0f, 1f)] private float m_DefaultMusicVolume = 1f;
        [SerializeField, Range(0f, 1f)] private float m_DefaultSfxVolume = 1f;

        public AudioMixer Mixer => m_Mixer;
        public string MasterParameter => m_MasterParameter;
        public string MusicParameter => m_MusicParameter;
        public string SfxParameter => m_SfxParameter;
        public float DefaultMasterVolume => m_DefaultMasterVolume;
        public float DefaultMusicVolume => m_DefaultMusicVolume;
        public float DefaultSfxVolume => m_DefaultSfxVolume;
    }
}
