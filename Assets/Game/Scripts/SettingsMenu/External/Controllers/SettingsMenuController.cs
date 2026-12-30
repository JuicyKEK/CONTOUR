using System.Collections.Generic;
using Game.Scripts.Localization.Data;
using Game.Scripts.SettingsMenu.Core;
using Game.Scripts.SettingsMenu.Data;
using Game.Scripts.SettingsMenu.View;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Scripts.SettingsMenu.Controllers
{
    /// <summary>
    /// Окно настроек. В главном меню применяет сохранённое при запуске игры и открывается своей кнопкой. В меню паузы этот
    /// объект и его кнопка выключены: окно открывает и закрывает само меню (<see cref="Open"/>, <see cref="Back"/>).
    /// </summary>
    public class SettingsMenuController : MonoBehaviour
    {
        [SerializeField] private LocalizationConfig m_LocalizationConfig;
        [SerializeField] private AudioSettingsConfig m_AudioConfig;
        [SerializeField] private VideoSettingsConfig m_VideoConfig;

        [SerializeField] private Button m_OpenButton;
        [SerializeField] private SettingsWindowView m_Window;

        [Header("Вкладки")]
        [SerializeField] private AudioSettingsTabView m_AudioTab;
        [SerializeField] private VideoSettingsTabView m_VideoTab;
        [SerializeField] private GameSettingsTabView m_GameTab;

        private readonly List<ISettingsTab> m_Tabs = new();
        private SettingsWindowViewModel m_ViewModel;

        public bool IsOpen => m_ViewModel != null && m_ViewModel.IsOpen.CurrentValue;

        private void Start()
        {
            EnsureInitialized();
        }

        /// <summary>
        /// Включает и сам объект, если он выключен.
        /// </summary>
        public void Open()
        {
            gameObject.SetActive(true);
            EnsureInitialized();
            m_ViewModel.Open();
        }

        /// <summary>
        /// То же, что кнопка "Назад".
        /// </summary>
        public void Back()
        {
            m_ViewModel?.Back();
        }

        private void EnsureInitialized()
        {
            if (m_ViewModel != null)
            {
                return;
            }

            var session = GameSettingsSession.GetOrCreate(m_LocalizationConfig, m_AudioConfig, m_VideoConfig);
            var autotune = new AutotuneService(session.Video, new LocationAutotunePlace(m_VideoConfig.Autotune),
                new FrameTimeMeter(m_VideoConfig.Autotune));

            var audioTab = new AudioSettingsTabViewModel(session.Audio);
            var videoTab = new VideoSettingsTabViewModel(session.Video, autotune);
            var gameTab = new GameSettingsTabViewModel(session.Language);
            m_Tabs.AddRange(new ISettingsTab[] { audioTab, videoTab, gameTab });

            m_AudioTab.Bind(audioTab);
            m_VideoTab.Bind(videoTab);
            m_GameTab.Bind(gameTab);

            m_ViewModel = new SettingsWindowViewModel(m_Tabs);
            m_Window.Bind(m_ViewModel);
            m_OpenButton.onClick.AddListener(m_ViewModel.Open);
        }

        private void OnDestroy()
        {
            m_ViewModel?.Dispose();
            m_Tabs.ForEach(tab => tab.Dispose());
        }
    }
}
