using System;
using System.Collections.Generic;
using System.Linq;
using R3;

namespace Game.Scripts.SettingsMenu.Core
{
    /// <summary>
    /// Окно настроек: вкладки, "Сохранить" и "Назад".
    /// </summary>
    public class SettingsWindowViewModel : IDisposable
    {
        private readonly IReadOnlyList<ISettingsTab> m_Tabs;
        private readonly ReactiveProperty<bool> m_IsOpen = new(false);
        private readonly ReactiveProperty<int> m_SelectedTab = new(0);
        private readonly ReadOnlyReactiveProperty<bool> m_CanSave;

        public SettingsWindowViewModel(IReadOnlyList<ISettingsTab> tabs)
        {
            m_Tabs = tabs;
            m_CanSave = Observable.CombineLatest(tabs.Select(tab => tab.HasChanges))
                .Select(changes => changes.Any(hasChanges => hasChanges))
                .ToReadOnlyReactiveProperty();
        }

        public ReadOnlyReactiveProperty<bool> IsOpen => m_IsOpen;
        public ReadOnlyReactiveProperty<int> SelectedTab => m_SelectedTab;
        public ReadOnlyReactiveProperty<bool> CanSave => m_CanSave;

        public void Open()
        {
            RevertAll();
            m_SelectedTab.Value = 0;
            m_IsOpen.Value = true;
        }

        public void SelectTab(int index)
        {
            m_SelectedTab.Value = index;
        }

        public void Save()
        {
            foreach (var tab in m_Tabs)
            {
                // Без изменений не трогаем: применение видео пересоздаёт рендер и даёт заметную задержку.
                if (tab.HasChanges.CurrentValue)
                {
                    tab.Save();
                }
            }
        }

        /// <summary>
        /// Закрывает окно. Несохранённое возвращается к сохранённому.
        /// </summary>
        public void Back()
        {
            RevertAll();
            m_IsOpen.Value = false;
        }

        public void Dispose()
        {
            m_CanSave.Dispose();
            m_SelectedTab.Dispose();
            m_IsOpen.Dispose();
        }

        private void RevertAll()
        {
            foreach (var tab in m_Tabs)
            {
                tab.Revert();
            }
        }
    }
}
