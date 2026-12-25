using System;
using Game.Scripts.SettingsMenu.Core;
using R3;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Scripts.SettingsMenu.View
{
    /// <summary>
    /// Окно настроек: кнопки вкладок, "Сохранить" и "Назад".
    /// </summary>
    public class SettingsWindowView : MonoBehaviour
    {
        [Serializable]
        private class Tab
        {
            public Button Button;
            public TMP_Text Title;
            public SettingsTabView Content;
        }

        [Tooltip("По порядку: Звук, Видео, Настройки игры.")]
        [SerializeField] private Tab[] m_Tabs;

        [SerializeField] private Color m_SelectedTabColor = Color.white;
        [SerializeField] private Color m_TabColor = Color.gray;

        [SerializeField] private Button m_SaveButton;
        [SerializeField] private Button m_BackButton;

        private readonly CompositeDisposable m_Disposables = new();

        public void Bind(SettingsWindowViewModel viewModel)
        {
            for (int i = 0; i < m_Tabs.Length; i++)
            {
                int index = i;
                m_Tabs[i].Button.onClick.AddListener(() => viewModel.SelectTab(index));
            }

            m_SaveButton.onClick.AddListener(viewModel.Save);
            m_BackButton.onClick.AddListener(viewModel.Back);

            viewModel.IsOpen
                .Subscribe(isOpen => gameObject.SetActive(isOpen))
                .AddTo(m_Disposables);

            viewModel.SelectedTab
                .Subscribe(ShowTab)
                .AddTo(m_Disposables);

            viewModel.CanSave
                .Subscribe(canSave => m_SaveButton.interactable = canSave)
                .AddTo(m_Disposables);
        }

        private void ShowTab(int selectedIndex)
        {
            for (int i = 0; i < m_Tabs.Length; i++)
            {
                m_Tabs[i].Content.SetVisible(i == selectedIndex);
                m_Tabs[i].Title.color = i == selectedIndex ? m_SelectedTabColor : m_TabColor;
            }
        }

        private void OnDestroy()
        {
            m_Disposables.Dispose();
        }
    }
}
