using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Game.Scripts.Localization.Core;
using Game.Scripts.SettingsMenu.Data;
using R3;
using UnityEngine;

namespace Game.Scripts.SettingsMenu.Core
{
    /// <summary>
    /// Автоподбор графики во вкладке "Видео": нужная частота кадров, ход загрузки места и замера, итог.
    /// </summary>
    public class AutotuneViewModel : IDisposable
    {
        private readonly AutotuneService m_Service;
        private readonly Func<VideoSettingsData> m_ReadDraft;
        private readonly Action<VideoSettingsData> m_ShowResult;

        private readonly OptionRow<int> m_TargetFrameRate = new("Сколько FPS нужно", frameRate => $"{frameRate} FPS");
        private readonly ReactiveProperty<bool> m_IsRunning = new(false);
        private readonly ReactiveProperty<float> m_Progress = new(0f);
        private readonly ReactiveProperty<string> m_Status = new(string.Empty);
        private readonly IDisposable m_LanguageSubscription;

        private CancellationTokenSource m_Cancellation;

        public AutotuneViewModel(AutotuneService service, AutotuneConfig config, Func<VideoSettingsData> readDraft,
            Action<VideoSettingsData> showResult)
        {
            m_Service = service;
            m_ReadDraft = readDraft;
            m_ShowResult = showResult;

            m_TargetFrameRate.SetValues(config.TargetFrameRates);
            m_TargetFrameRate.Select(config.DefaultTargetFrameRate);

            // Итог собран на прежнем языке, и к этому моменту он уже сохранён вместе с языком.
            m_LanguageSubscription = Localizer.TextLanguage.Skip(1).Subscribe(_ => ClearStatus());
        }

        public IOptionRow TargetFrameRate => m_TargetFrameRate;
        public ReadOnlyReactiveProperty<bool> IsRunning => m_IsRunning;

        /// <summary>
        /// От 0 до 1.
        /// </summary>
        public ReadOnlyReactiveProperty<float> Progress => m_Progress;

        public ReadOnlyReactiveProperty<string> Status => m_Status;

        public void Run()
        {
            if (!m_IsRunning.Value)
            {
                RunAsync().Forget();
            }
        }

        /// <summary>
        /// <see cref="IsRunning"/> остаётся true, пока место замера не закроется.
        /// </summary>
        public void Cancel()
        {
            if (m_Cancellation != null)
            {
                m_Status.Value = "Отменяем";
                m_Cancellation.Cancel();
            }
        }

        public void ClearStatus()
        {
            m_Status.Value = string.Empty;
        }

        public void Dispose()
        {
            m_Cancellation?.Cancel();
            m_LanguageSubscription.Dispose();
            m_TargetFrameRate.Dispose();
            m_IsRunning.Dispose();
            m_Progress.Dispose();
            m_Status.Dispose();
        }

        private async UniTaskVoid RunAsync()
        {
            using var cancellation = new CancellationTokenSource();
            m_Cancellation = cancellation;
            m_IsRunning.Value = true;
            ShowProgress(AutotuneProgress.CreateLoading(0f));

            try
            {
                var result = await m_Service.RunAsync(m_ReadDraft(), m_TargetFrameRate.Value, ShowProgress, cancellation.Token);
                m_ShowResult(result.Settings);
                m_Status.Value = GetResultText(result);
            }
            catch (OperationCanceledException)
            {
                ShowFailure("Подбор отменён");
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                ShowFailure("Подбор не удался. Выберите качество графики сами");
            }
            finally
            {
                m_Cancellation = null;

                if (!m_IsRunning.IsDisposed)
                {
                    m_IsRunning.Value = false;
                }
            }
        }

        private void ShowProgress(AutotuneProgress progress)
        {
            // После отмены место ещё догружается, а меню может быть уже закрыто.
            if (m_Cancellation.IsCancellationRequested)
            {
                return;
            }

            m_Progress.Value = progress.Value;
            m_Status.Value = progress.Title != null
                ? Localizer.Format("Проверяем: {0}", progress.Title)
                : "Загружаем тяжёлое место игры";
        }

        private void ShowFailure(string status)
        {
            // Окно могли закрыть вместе с меню - тогда показывать уже нечего.
            if (!m_Status.IsDisposed)
            {
                m_Status.Value = status;
            }
        }

        private string GetResultText(AutotuneResult result)
        {
            int frameRate = Mathf.RoundToInt(1000f / result.Forecast.Total);

            return result.IsTargetReached
                ? Localizer.Format("Подобрано: {0}. Чтобы применить, нажмите Сохранить", result.Title)
                : Localizer.Format("Для {0} FPS не хватает и самых лёгких настроек: в тяжёлых местах будет около {1} FPS. " +
                                   "Чтобы применить, нажмите Сохранить", m_TargetFrameRate.Value, frameRate);
        }
    }
}
