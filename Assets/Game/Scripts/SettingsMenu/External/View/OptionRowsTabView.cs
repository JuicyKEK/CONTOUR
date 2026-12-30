using System.Collections.Generic;
using Game.Scripts.SettingsMenu.Core;
using UnityEngine;

namespace Game.Scripts.SettingsMenu.View
{
    /// <summary>
    /// Вкладка из строк с выбором. Строки создаёт из шаблона по списку из модели.
    /// </summary>
    public abstract class OptionRowsTabView : SettingsTabView
    {
        [Header("Строки")]
        [Tooltip("Выключенная строка внутри списка.")]
        [SerializeField] private OptionRowView m_RowTemplate;
        [SerializeField] private RectTransform m_RowsRoot;

        protected void BindRows(IReadOnlyList<IOptionRow> rows)
        {
            foreach (var row in rows)
            {
                var view = Instantiate(m_RowTemplate, m_RowsRoot);
                view.name = row.Title;
                view.Bind(row);
            }
        }
    }
}
