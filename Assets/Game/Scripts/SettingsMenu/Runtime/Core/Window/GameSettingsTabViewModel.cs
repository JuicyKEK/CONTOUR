using R3;

namespace Game.Scripts.SettingsMenu.Core
{
    /// <summary>
    /// Вкладка "Настройки игры". Настроек в ней пока нет: здесь будет выбор языка. Тогда вместо этого класса понадобится
    /// наследник <see cref="SettingsTabViewModel{TData}"/> со своим разделом, как у звука.
    /// </summary>
    public class GameSettingsTabViewModel : ISettingsTab
    {
        private readonly ReactiveProperty<bool> m_HasChanges = new(false);

        public ReadOnlyReactiveProperty<bool> HasChanges => m_HasChanges;

        public void Save()
        {
        }

        public void Revert()
        {
        }

        public void ResetToDefaults()
        {
        }

        public void Dispose()
        {
            m_HasChanges.Dispose();
        }
    }
}
