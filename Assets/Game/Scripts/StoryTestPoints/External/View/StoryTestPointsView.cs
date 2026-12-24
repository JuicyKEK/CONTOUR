using System.Collections.Generic;
using Game.Scripts.StoryTestPoints.Core;
using R3;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Scripts.StoryTestPoints.View
{
    /// <summary>
    /// Выпадающий список тестовых точек загрузки и кнопка загрузки в главном меню.
    /// </summary>
    public class StoryTestPointsView : MonoBehaviour
    {
        [SerializeField] private TMP_Dropdown m_Dropdown;
        [SerializeField] private Button m_LoadButton;

        private readonly CompositeDisposable m_Disposables = new();

        public void Bind(StoryTestPointsViewModel viewModel)
        {
            m_Dropdown.ClearOptions();
            m_Dropdown.AddOptions(new List<string>(viewModel.Labels));

            viewModel.SelectedIndex
                .Subscribe(index => m_Dropdown.SetValueWithoutNotify(index))
                .AddTo(m_Disposables);

            viewModel.CanLoad
                .Subscribe(canLoad => m_LoadButton.interactable = canLoad)
                .AddTo(m_Disposables);

            m_Dropdown.onValueChanged.AddListener(index => viewModel.SelectedIndex.Value = index);
            m_LoadButton.onClick.AddListener(viewModel.Load);
        }

        private void OnDestroy()
        {
            m_Disposables.Dispose();
        }
    }
}
