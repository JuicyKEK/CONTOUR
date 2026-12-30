using Game.Scripts.SettingsMenu.Core;

namespace Game.Scripts.SettingsMenu.View
{
    /// <summary>
    /// Вкладка "Настройки игры": языки текста и озвучки.
    /// </summary>
    public class GameSettingsTabView : OptionRowsTabView
    {
        public void Bind(GameSettingsTabViewModel viewModel)
        {
            BindTab(viewModel);
            BindRows(viewModel.Rows);
        }
    }
}
