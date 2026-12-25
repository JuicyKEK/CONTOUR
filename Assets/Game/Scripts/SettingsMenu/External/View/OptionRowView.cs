using System.Collections.Generic;
using Game.Scripts.SettingsMenu.Core;
using R3;
using TMPro;
using UnityEngine;

namespace Game.Scripts.SettingsMenu.View
{
    /// <summary>
    /// Строка настройки: название и выпадающий список.
    /// </summary>
    public class OptionRowView : MonoBehaviour
    {
        [SerializeField] private TMP_Text m_Title;
        [SerializeField] private TMP_Dropdown m_Dropdown;

        private readonly CompositeDisposable m_Disposables = new();

        public void Bind(IOptionRow row)
        {
            m_Title.text = row.Title;

            row.Options
                .Subscribe(options => SetOptions(options, row.SelectedIndex.CurrentValue))
                .AddTo(m_Disposables);

            row.SelectedIndex
                .Subscribe(index => m_Dropdown.SetValueWithoutNotify(index))
                .AddTo(m_Disposables);

            row.IsVisible
                .Subscribe(isVisible => gameObject.SetActive(isVisible))
                .AddTo(m_Disposables);

            row.IsInteractable
                .Subscribe(isInteractable => m_Dropdown.interactable = isInteractable)
                .AddTo(m_Disposables);

            m_Dropdown.onValueChanged.AddListener(row.Choose);
        }

        private void SetOptions(IReadOnlyList<string> options, int selectedIndex)
        {
            m_Dropdown.ClearOptions();
            m_Dropdown.AddOptions(new List<string>(options));
            m_Dropdown.SetValueWithoutNotify(selectedIndex);
        }

        private void OnDestroy()
        {
            m_Disposables.Dispose();
        }
    }
}
