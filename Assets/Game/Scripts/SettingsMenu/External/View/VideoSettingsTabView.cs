using Game.Scripts.SettingsMenu.Core;
using UnityEngine;

namespace Game.Scripts.SettingsMenu.View
{
    /// <summary>
    /// Вкладка "Видео". Строки создаёт из шаблона по списку из модели: у нового параметра графики строка появится сама.
    /// </summary>
    public class VideoSettingsTabView : SettingsTabView
    {
        [SerializeField] private AutotuneView m_Autotune;

        [Header("Строки")]
        [Tooltip("Выключенная строка внутри списка.")]
        [SerializeField] private OptionRowView m_RowTemplate;
        [SerializeField] private RectTransform m_RowsRoot;

        public void Bind(VideoSettingsTabViewModel viewModel)
        {
            BindTab(viewModel);
            m_Autotune.Bind(viewModel.Autotune);

            foreach (var row in viewModel.Rows)
            {
                var view = Instantiate(m_RowTemplate, m_RowsRoot);
                view.name = row.Title;
                view.Bind(row);
            }
        }
    }
}
