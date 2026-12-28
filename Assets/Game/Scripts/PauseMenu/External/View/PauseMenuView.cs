using System;
using JuicyDI.Attributes;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Game.Scripts.PauseMenu.View
{
    /// <summary>
    /// Меню паузы (<see cref="Controllers.PauseMenuController"/>): затемнение и кнопки "Продолжить", "Настройки", "Выйти в
    /// главное меню". Пока меню закрыто, всё это выключено.
    /// </summary>
    [JDIMonoController]
    public class PauseMenuView : MonoBehaviour
    {
        [Tooltip("Всё, что видно в меню: затемнение, кнопки и окно настроек.")]
        [SerializeField] private GameObject m_Root;
        [SerializeField] private Button m_ResumeButton;
        [SerializeField] private Button m_SettingsButton;
        [SerializeField] private Button m_MainMenuButton;

        private Action m_OnResume;
        private Action m_OnSettings;
        private Action m_OnMainMenu;

        public void Init(Action onResume, Action onSettings, Action onMainMenu)
        {
            m_OnResume = onResume;
            m_OnSettings = onSettings;
            m_OnMainMenu = onMainMenu;

            m_ResumeButton.onClick.AddListener(OnResumeClicked);
            m_SettingsButton.onClick.AddListener(OnSettingsClicked);
            m_MainMenuButton.onClick.AddListener(OnMainMenuClicked);
        }

        public void Show()
        {
            // Иначе кнопка, нажатая в прошлый раз, осталась бы выбранной.
            if (EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(null);
            }

            m_Root.SetActive(true);
        }

        public void Hide()
        {
            m_Root.SetActive(false);
        }

        private void OnResumeClicked()
        {
            m_OnResume?.Invoke();
        }

        private void OnSettingsClicked()
        {
            m_OnSettings?.Invoke();
        }

        private void OnMainMenuClicked()
        {
            m_OnMainMenu?.Invoke();
        }

        private void OnDestroy()
        {
            m_ResumeButton.onClick.RemoveListener(OnResumeClicked);
            m_SettingsButton.onClick.RemoveListener(OnSettingsClicked);
            m_MainMenuButton.onClick.RemoveListener(OnMainMenuClicked);
        }
    }
}
