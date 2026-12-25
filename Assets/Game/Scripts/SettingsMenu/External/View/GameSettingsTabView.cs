using Game.Scripts.SettingsMenu.Core;

namespace Game.Scripts.SettingsMenu.View
{
    /// <summary>
    /// Вкладка "Настройки игры". Пока пустая: здесь будет выбор языка.
    /// </summary>
    public class GameSettingsTabView : SettingsTabView
    {
        public void Bind(GameSettingsTabViewModel viewModel)
        {
            BindTab(viewModel);
        }
    }
}
