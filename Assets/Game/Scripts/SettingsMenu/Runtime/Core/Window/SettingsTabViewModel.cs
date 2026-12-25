using R3;
using UnityEngine;

namespace Game.Scripts.SettingsMenu.Core
{
    /// <summary>
    /// Вкладка, за которой стоит раздел настроек: показывает черновик и сравнивает его с сохранённым.
    /// </summary>
    public abstract class SettingsTabViewModel<TData> : ISettingsTab where TData : class
    {
        private readonly SettingsSection<TData> m_Section;
        private readonly ReactiveProperty<bool> m_HasChanges = new(false);

        protected SettingsTabViewModel(SettingsSection<TData> section)
        {
            m_Section = section;
        }

        public ReadOnlyReactiveProperty<bool> HasChanges => m_HasChanges;

        protected CompositeDisposable Disposables { get; } = new();

        public void Save()
        {
            m_Section.Save(ReadDraft());
            RefreshHasChanges();
        }

        public void Revert()
        {
            ShowDraft(m_Section.Saved);
            RefreshHasChanges();
        }

        public void ResetToDefaults()
        {
            ShowDraft(CreateDefaults());
            RefreshHasChanges();
        }

        public virtual void Dispose()
        {
            Disposables.Dispose();
            m_HasChanges.Dispose();
        }

        protected virtual TData CreateDefaults()
        {
            return m_Section.CreateDefaults();
        }

        /// <summary>
        /// Собирает новый объект из того, что сейчас выбрано в окне.
        /// </summary>
        protected abstract TData ReadDraft();

        protected abstract void ShowDraft(TData data);

        protected void RefreshHasChanges()
        {
            m_HasChanges.Value = JsonUtility.ToJson(ReadDraft()) != JsonUtility.ToJson(m_Section.Saved);
        }
    }
}
