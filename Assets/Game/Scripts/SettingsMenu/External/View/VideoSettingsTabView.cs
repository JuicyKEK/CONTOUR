using Game.Scripts.SettingsMenu.Core;
using UnityEngine;

namespace Game.Scripts.SettingsMenu.View
{
    /// <summary>
    /// Вкладка "Видео". У нового параметра графики строка появится сама.
    /// </summary>
    public class VideoSettingsTabView : OptionRowsTabView
    {
        [SerializeField] private AutotuneView m_Autotune;

        public void Bind(VideoSettingsTabViewModel viewModel)
        {
            BindTab(viewModel);
            m_Autotune.Bind(viewModel.Autotune);
            BindRows(viewModel.Rows);
        }
    }
}
