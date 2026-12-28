using Game.Scripts.SettingsMenu.Core;
using R3;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Scripts.SettingsMenu.View
{
    /// <summary>
    /// Автоподбор: выбор FPS, кнопка запуска и заставка с ходом замера поверх окна.
    /// </summary>
    public class AutotuneView : MonoBehaviour
    {
        [SerializeField] private OptionRowView m_TargetFrameRate;
        [SerializeField] private Button m_RunButton;
        [SerializeField] private TMP_Text m_Result;

        [Header("Во время замера")]
        [Tooltip("Закрывает всё окно, чтобы настройки не меняли посреди замера. Само окно закрывает место замера.")]
        [SerializeField] private GameObject m_ProgressRoot;
        [SerializeField] private TMP_Text m_ProgressText;
        [SerializeField] private Image m_ProgressBar;
        [SerializeField] private Button m_CancelButton;

        private readonly CompositeDisposable m_Disposables = new();

        public void Bind(AutotuneViewModel viewModel)
        {
            m_TargetFrameRate.Bind(viewModel.TargetFrameRate);
            m_RunButton.onClick.AddListener(viewModel.Run);
            m_CancelButton.onClick.AddListener(viewModel.Cancel);

            viewModel.IsRunning
                .Subscribe(ShowRunning)
                .AddTo(m_Disposables);

            viewModel.Progress
                .Subscribe(progress => m_ProgressBar.fillAmount = progress)
                .AddTo(m_Disposables);

            viewModel.Status
                .Subscribe(ShowStatus)
                .AddTo(m_Disposables);
        }

        private void ShowRunning(bool isRunning)
        {
            bool wasRunning = m_ProgressRoot.activeSelf;
            m_ProgressRoot.SetActive(isRunning);

            // С клавиатуры или геймпада под заставкой можно было бы дойти до "Назад", закрыть окно и увидеть место замера.
            // Поэтому выбрана "Отмена": навигация у неё выключена, с неё не уйти.
            if (isRunning)
            {
                m_CancelButton.Select();
            }
            else if (wasRunning)
            {
                m_RunButton.Select();
            }
        }

        private void ShowStatus(string status)
        {
            m_ProgressText.text = status;
            m_Result.text = status;
        }

        private void OnDestroy()
        {
            m_Disposables.Dispose();
        }
    }
}
