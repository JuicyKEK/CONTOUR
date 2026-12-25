using System.Collections.Generic;
using Game.Scripts.SettingsMenu.Core;
using Game.Scripts.SettingsMenu.Data;
using Game.Scripts.SettingsMenu.View;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Scripts.SettingsMenu.Controllers
{
    /// <summary>
    /// Настройки в главном меню: применяет сохранённое при запуске игры и открывает окно по кнопке.
    /// </summary>
    public class SettingsMenuController : MonoBehaviour
    {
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

        private void Start()
        {
            var session = GameSettingsSession.GetOrCreate(m_AudioConfig, m_VideoConfig);
            var autotune = new AutotuneService(session.Video, new FrameTimeMeter(m_VideoConfig.Autotune));

            var audioTab = new AudioSettingsTabViewModel(session.Audio);
            var videoTab = new VideoSettingsTabViewModel(session.Video, autotune);
            var gameTab = new GameSettingsTabViewModel();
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
