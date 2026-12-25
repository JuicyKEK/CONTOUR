using Game.Scripts.SettingsMenu.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Scripts.SettingsMenu.View
{
    /// <summary>
    /// Содержимое вкладки с кнопкой "Вернуть стандартные настройки".
    /// </summary>
    public abstract class SettingsTabView : MonoBehaviour
    {
        [SerializeField] private Button m_ResetButton;

        public void SetVisible(bool isVisible)
        {
            gameObject.SetActive(isVisible);
        }

        protected void BindTab(ISettingsTab tab)
        {
            m_ResetButton.onClick.AddListener(tab.ResetToDefaults);
        }
    }
}
