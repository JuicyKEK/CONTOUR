using System;
using System.Collections.Generic;
using Game.Scripts.Instructions.Interfaces;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Scripts.Instructions.View
{
    /// <summary>
    /// Панель кассетного плеера: тоглы страниц, сами страницы (ScrollView с разделами и кассетами) и блок
    /// проигрывания - название кассеты, полоса прогресса с перемоткой и кнопки паузы/Play. Показывает состояние
    /// плеера (<see cref="ICassettePlayer"/>) и передаёт ему нажатия (<see cref="ICassettePlayerCommands"/>).
    ///
    /// Страницы спавнятся и заполняются один раз на старте. При каждом открытии панели (и при переключении
    /// страницы) обновляется только выбранная страница.
    ///
    /// Блок проигрывания виден, пока открыта панель и выбрана кассета: после закрытия и открытия панели он
    /// снова показывает ту же кассету - играющую, на паузе или доигравшую. Все его поля, кроме кнопки паузы,
    /// можно не назначать. Если не назначена кнопка Play, кнопка паузы сама переключает паузу и Play.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(121)]
    public class CassettePlayerView : MonoBehaviour, ISequence
    {
        [Inject] private ICassettePlayer m_Player;
        [Inject] private ICassettePlayerCommands m_Commands;
        [Inject] private ICassettePages m_PageSource;

        [Header("Корень панели")]
        [Tooltip("Корневой объект всей панели плеера (левая часть с макетом + правая часть со списком).")]
        [SerializeField] private GameObject m_Root;

        [Header("Список страниц")]
        [Tooltip("Контейнер, в который спавнятся тоглы страниц.")]
        [SerializeField] private Transform m_PageButtonsContent;
        [Tooltip("ToggleGroup тоглов страниц (обычно висит на контейнере тоглов).")]
        [SerializeField] private ToggleGroup m_PageToggleGroup;
        [Tooltip("Контейнер, в который спавнятся страницы (ScrollView). Видна только выбранная страница.")]
        [SerializeField] private Transform m_PageContent;
        [SerializeField] private CassettePageToggleView m_PageTogglePrefab;
        [SerializeField] private CassettePageView m_PagePrefab;

        [Header("Список разделов/кассет")]
        [SerializeField] private CassetteSectionRowView m_SectionRowPrefab;
        [SerializeField] private CassetteTapeRowView m_TapeRowPrefab;

        [Header("Проигрывание кассеты")]
        [Tooltip("Общий объект блока проигрывания (название, полоса, кнопки). Скрыт, пока не выбрана ни одна " +
                 "кассета. Можно не назначать - тогда скрываются только сами элементы.")]
        [SerializeField] private GameObject m_PlaybackRoot;
        [Tooltip("Название выбранной кассеты.")]
        [SerializeField] private TMP_Text m_TapeTitleText;
        [Tooltip("Полоса прогресса кассеты (Slider): показывает, сколько проиграно; перетаскиванием - перемотка.")]
        [SerializeField] private Slider m_ProgressSlider;
        [Tooltip("Кнопка паузы - видна, пока кассета играет.")]
        [SerializeField] private Button m_PauseButton;
        [Tooltip("Кнопка Play - видна вместо паузы, когда кассета на паузе (продолжает с того же места) или " +
                 "доиграла (запускает с начала).")]
        [SerializeField] private Button m_PlayButton;
        [Tooltip("Кнопка перемотки назад (на сколько секунд - задаёт CassettePlayerController).")]
        [SerializeField] private Button m_SkipBackButton;
        [Tooltip("Кнопка перемотки вперёд (на сколько секунд - задаёт CassettePlayerController).")]
        [SerializeField] private Button m_SkipForwardButton;

        private readonly List<CassettePageToggleView> m_PageToggles = new();
        private readonly List<CassettePageView> m_Pages = new();

        private readonly CompositeDisposable m_Disposables = new();
        private CassetteSeekSliderView m_SeekSlider;
        private int m_PageCount;
        // -1 - страниц нет.
        private int m_SelectedPageIndex = -1;

        private void Awake()
        {
            if (m_ProgressSlider != null && !m_ProgressSlider.TryGetComponent(out m_SeekSlider))
            {
                m_SeekSlider = m_ProgressSlider.gameObject.AddComponent<CassetteSeekSliderView>();
            }

            SetPlaybackVisible(false);
        }

        public void MethodInit()
        {
        }

        // После CassettePlayerController: в своём MethodStart он собирает страницы.
        public void MethodStart()
        {
            // В сцене без плеера JuicyDI уже написал ошибку - не роняем остальной старт сцены.
            if (m_Player == null)
            {
                return;
            }

            BindPlaybackActions();
            BuildPages(m_PageSource.GetPages());

            m_Player.IsOpen
                .Subscribe(OnOpenChanged)
                .AddTo(m_Disposables);

            m_Player.CurrentTape
                .Subscribe(_ => RefreshPlayback())
                .AddTo(m_Disposables);

            m_Player.IsPlaying
                .Subscribe(_ => RefreshPlayback())
                .AddTo(m_Disposables);

            m_Player.Progress
                .Where(_ => m_Player.IsOpen.CurrentValue)
                .Subscribe(SetProgress)
                .AddTo(m_Disposables);
        }

        private void OnOpenChanged(bool isOpen)
        {
            if (!isOpen)
            {
                SetVisible(false);
                RefreshPlayback();
                return;
            }

            // Пока панель была закрыта, могли найтись новые кассеты.
            RefreshPage(m_SelectedPageIndex);
            SetVisible(true);
            RefreshPlayback();
            RebuildLayout();
        }

        /// <summary>
        /// Блок проигрывания: виден, пока открыта панель и выбрана кассета.
        /// </summary>
        private void RefreshPlayback()
        {
            var tape = m_Player.CurrentTape.CurrentValue;

            if (tape == null || !m_Player.IsOpen.CurrentValue)
            {
                SetPlaybackVisible(false);
                return;
            }

            SetTapeTitle(tape.DisplayName);
            SetProgress(m_Player.Progress.CurrentValue);
            SetPlaybackVisible(true);
        }

        private void SetVisible(bool isVisible)
        {
            if (m_Root != null)
            {
                m_Root.SetActive(isVisible);
            }
        }

        /// <summary>
        /// Немедленно пересчитывает вёрстку панели (после открытия/смены страницы, чтобы layout-группы
        /// не отрисовали один кадр со старыми размерами).
        /// </summary>
        private void RebuildLayout()
        {
            if (m_Root != null && m_Root.transform is RectTransform rootRect)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(rootRect);
            }
        }

        private void BindPlaybackActions()
        {
            SetButtonAction(m_SkipBackButton, m_Commands.SkipBack);
            SetButtonAction(m_SkipForwardButton, m_Commands.SkipForward);
            SetButtonAction(m_PauseButton, OnPauseButtonClicked);
            SetButtonAction(m_PlayButton, m_Commands.Resume);

            if (m_SeekSlider != null)
            {
                m_SeekSlider.Setup(m_Commands.Seek);
            }
        }

        /// <summary>
        /// Показывает или прячет весь блок проигрывания (название, полосу, кнопки).
        /// </summary>
        private void SetPlaybackVisible(bool isVisible)
        {
            if (m_PlaybackRoot != null)
            {
                m_PlaybackRoot.SetActive(isVisible);
            }

            SetActive(m_TapeTitleText, isVisible);
            SetActive(m_ProgressSlider, isVisible);
            SetActive(m_SkipBackButton, isVisible);
            SetActive(m_SkipForwardButton, isVisible);

            if (isVisible)
            {
                SetPlaying(m_Player.IsPlaying.CurrentValue);
            }
            else
            {
                SetActive(m_PauseButton, false);
                SetActive(m_PlayButton, false);
            }
        }

        private void SetTapeTitle(string title)
        {
            if (m_TapeTitleText != null)
            {
                m_TapeTitleText.text = title;
            }
        }

        /// <summary>
        /// Сколько проиграно (0..1). Пока игрок держит ползунок, полоса не обновляется.
        /// </summary>
        private void SetProgress(float progress)
        {
            if (m_SeekSlider != null)
            {
                m_SeekSlider.SetProgress(progress);
            }
        }

        /// <summary>
        /// Кассета играет - видна кнопка паузы; на паузе или доиграла - кнопка Play.
        /// </summary>
        private void SetPlaying(bool isPlaying)
        {
            if (m_PlayButton == null)
            {
                // Кнопки Play нет - кнопка паузы видна всегда и переключает паузу и Play.
                SetActive(m_PauseButton, true);
                return;
            }

            SetActive(m_PauseButton, isPlaying);
            SetActive(m_PlayButton, !isPlaying);
        }

        private void OnPauseButtonClicked()
        {
            if (m_PlayButton == null && !m_Player.IsPlaying.CurrentValue)
            {
                m_Commands.Resume();
                return;
            }

            m_Commands.Pause();
        }

        private static void SetButtonAction(Button button, Action onClicked)
        {
            if (button == null)
            {
                return;
            }

            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(() => onClicked());
        }

        private static void SetActive(Component component, bool isActive)
        {
            if (component != null && component.gameObject.activeSelf != isActive)
            {
                component.gameObject.SetActive(isActive);
            }
        }

        /// <summary>
        /// Спавнит по тоглу и странице на каждую страницу и заполняет все страницы разделами и кассетами.
        /// Вызывается один раз на старте - дальше страницы только обновляются через <see cref="RefreshPage"/>.
        /// </summary>
        private void BuildPages(IReadOnlyList<CassettePageRowData> pages)
        {
            m_PageCount = pages.Count;

            if (m_PageToggleGroup != null)
            {
                // Всегда выбрана ровно одна страница - повторный клик по активному тоглу не должен его снимать.
                m_PageToggleGroup.allowSwitchOff = false;
            }

            for (int i = 0; i < m_PageCount; i++)
            {
                int pageIndex = i;
                var pageData = pages[i];

                var pageToggle = GetPageToggle(i);
                pageToggle.gameObject.SetActive(true);
                pageToggle.Setup(pageData.PageName, pageData.PageColor, m_PageToggleGroup,
                    () => SelectPage(pageIndex, true));

                GetPage(i).Build(pageData.Sections, m_Commands.PlayTape);
            }

            for (int i = m_PageCount; i < m_PageToggles.Count; i++)
            {
                m_PageToggles[i].gameObject.SetActive(false);
                m_Pages[i].SetVisible(false);
            }

            int selectedPageIndex = m_PageCount == 0 ? -1 : Mathf.Clamp(m_SelectedPageIndex, 0, m_PageCount - 1);
            SelectPage(selectedPageIndex, false);
        }

        /// <summary>
        /// Обновляет разделы и кассеты одной страницы (без спавна новых страниц).
        /// </summary>
        private void RefreshPage(int pageIndex)
        {
            if (pageIndex < 0 || pageIndex >= m_PageCount)
            {
                return;
            }

            m_Pages[pageIndex].Build(m_PageSource.GetSections(pageIndex), m_Commands.PlayTape);
        }

        private void SelectPage(int pageIndex, bool notify)
        {
            m_SelectedPageIndex = pageIndex;

            for (int i = 0; i < m_PageCount; i++)
            {
                bool isSelected = i == pageIndex;
                m_Pages[i].SetVisible(isSelected);
                m_PageToggles[i].SetIsOnWithoutNotify(isSelected);
            }

            if (notify && pageIndex >= 0)
            {
                RefreshPage(pageIndex);
                RebuildLayout();
            }
        }

        private CassettePageToggleView GetPageToggle(int index)
        {
            if (index >= m_PageToggles.Count)
            {
                m_PageToggles.Add(Instantiate(m_PageTogglePrefab, m_PageButtonsContent));
            }

            return m_PageToggles[index];
        }

        private CassettePageView GetPage(int index)
        {
            if (index >= m_Pages.Count)
            {
                var page = Instantiate(m_PagePrefab, m_PageContent);
                page.Init(m_SectionRowPrefab, m_TapeRowPrefab);
                m_Pages.Add(page);
            }

            return m_Pages[index];
        }

        private void OnDestroy()
        {
            m_Disposables.Dispose();
        }
    }
}

