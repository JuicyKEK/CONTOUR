using Game.Scripts.Contracts;
using Game.Scripts.Instructions.Data;
using Game.Scripts.Instructions.Interfaces;
using Game.Scripts.Instructions.View;
using JuicyDI;
using JuicyDI.Attributes;
using System.Collections.Generic;
using AZE.AdvancedFirstPerson;
using R3;
using UnityEngine;

namespace Game.Scripts.Instructions.Controllers
{
    /// <summary>
    /// Кассетный плеер: по TAB открывает/закрывает панель, по Esc закрывает (слева макет проигрывателя,
    /// справа страницы-тоглы, на каждой странице разделы с найденными/ненайденными кассетами).
    /// Пока панель открыта, движение камеры заблокировано и виден курсор мыши.
    ///
    /// Здесь - что происходит с плеером; как это выглядит, решают виды, подписанные на его состояние
    /// (<see cref="ICassettePlayer"/>): панель CassettePlayerView и модель в руках CassettePlayerModelView. Панель берёт
    /// отсюда страницы кассет (<see cref="ICassettePages"/>) и зовёт команды (<see cref="ICassettePlayerCommands"/>).
    ///
    /// Важно: закрытие панели (TAB ещё раз или Esc) НЕ останавливает проигрывание -
    /// кассета продолжает играть в фоне.
    ///
    /// Пауза - кассета стоит, вместо паузы кнопка Play, которая продолжает с того же места. Доиграла - тоже
    /// кнопка Play, но она запускает кассету с начала. Полосой прогресса и кнопками перемотки кассету можно
    /// перемотать (и доигравшую тоже - тогда Play продолжит с нового места).
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(120)]
    public class CassettePlayerController : MonoBehaviour, ISequence, IUpdateSequence, ICassettePlayer, ICassettePlayerCommands,
        ICassettePages
    {
        [Header("Данные")]
        [Tooltip("Все страницы кассет, доступные в игре (найденные/ненайденные кассеты определяются реестром в рантайме).")]
        [SerializeField] private AudioTapePageSO[] m_Pages;

        [Header("Воспроизведение")]
        [SerializeField] private AudioSource m_AudioSource;
        [Tooltip("Звук нажатия Play и перемотки - играет перед кассетой, пока догружается её аудио.")]
        [SerializeField] private AudioClip m_RewindClip;
        [Tooltip("Сколько секунд звук перемотки играет минимум, даже если аудио кассеты уже загружено " +
                 "(чтобы звук нажатия кнопки успел проиграться).")]
        [SerializeField, Min(0f)] private float m_MinRewindDuration = 1f;
        [Tooltip("На сколько секунд перематывают кнопки перемотки назад и вперёд.")]
        [SerializeField, Min(1f)] private float m_SkipSeconds = 10f;

        // Контроллер движения игрока - на время открытой панели плеера вращение камеры блокируется.
        [Inject] private IPlayerMoveController m_PlayerMoveController;
        [Inject] private IInputActions m_InputActions;
        [Inject] private IAudioTapeFoundRegistry m_Registry;

        private readonly List<AudioTapePageSO> m_ActivePages = new();
        private readonly Dictionary<string, AudioTapeDefinitionSO> m_TapesById = new();
        private readonly ReactiveProperty<bool> m_IsOpen = new(false);
        private readonly ReactiveProperty<AudioTapeDefinitionSO> m_CurrentTape = new(null);
        private readonly ReactiveProperty<bool> m_IsPlaying = new(false);
        private readonly ReactiveProperty<float> m_Progress = new(0f);
        private AudioTapePlayback m_Playback;

        public ReadOnlyReactiveProperty<bool> IsOpen => m_IsOpen;
        public ReadOnlyReactiveProperty<AudioTapeDefinitionSO> CurrentTape => m_CurrentTape;
        public ReadOnlyReactiveProperty<bool> IsPlaying => m_IsPlaying;
        public ReadOnlyReactiveProperty<float> Progress => m_Progress;

        public void MethodInit()
        {
        }

        public void MethodStart()
        {
            m_Playback = new AudioTapePlayback(m_AudioSource, m_RewindClip, m_MinRewindDuration);
            CollectPagesAndTapes();
            RegistryCaseToStart();
            m_InputActions.AddPressingButtonTabAction(ToggleOpen);
            m_InputActions.AddPressingMouseESCAction(OnEscPressed);
        }

        /// <summary>
        /// Отфильтровывает пустые ссылки на страницы (индексы m_ActivePages совпадают с индексами
        /// страниц во View) и собирает словарь кассет по TapeId с проверкой уникальности Id.
        /// </summary>
        private void CollectPagesAndTapes()
        {
            m_ActivePages.Clear();
            m_TapesById.Clear();

            if (m_Pages == null)
            {
                return;
            }

            foreach (var page in m_Pages)
            {
                if (page == null)
                {
                    continue;
                }

                m_ActivePages.Add(page);

                if (page.Sections == null)
                {
                    continue;
                }

                foreach (var section in page.Sections)
                {
                    if (section == null || section.Tapes == null)
                    {
                        continue;
                    }

                    foreach (var tape in section.Tapes)
                    {
                        RegisterTape(tape);
                    }
                }
            }
        }

        private void RegisterTape(AudioTapeDefinitionSO tape)
        {
            if (tape == null)
            {
                return;
            }

            if (string.IsNullOrEmpty(tape.TapeId))
            {
                Debug.LogError($"[CassettePlayerController] У кассеты '{tape.name}' не задан TapeId.", tape);
                return;
            }

            if (m_TapesById.TryGetValue(tape.TapeId, out var registeredTape))
            {
                if (registeredTape != tape)
                {
                    Debug.LogError($"[CassettePlayerController] TapeId '{tape.TapeId}' повторяется у " +
                                   $"'{registeredTape.name}' и '{tape.name}'. Id кассет должны быть уникальными " +
                                   "(по ним работает сохранение).", tape);
                }

                return;
            }

            m_TapesById.Add(tape.TapeId, tape);
        }

        private void RegistryCaseToStart()
        {
            foreach (var tape in m_TapesById.Values)
            {
                if (tape.OnStart)
                {
                    m_Registry.MarkTapeFound(tape.TapeId);
                }
            }
        }

        /// <summary>
        /// Вызывается общей системой обновления (см. <see cref="IUpdateSequence"/>).
        /// Всегда - замечает, что кассета доиграла (в том числе при закрытой панели).
        /// Пока панель открыта - обновляет состояние проигрывания для её видов.
        /// </summary>
        public void CustomUpdate()
        {
            if (m_Playback == null)
            {
                return;
            }

            m_Playback.Tick();

            if (m_IsOpen.Value)
            {
                PublishPlayback();
            }
        }

        private void ToggleOpen()
        {
            if (m_IsOpen.Value)
            {
                Close();
            }
            else
            {
                Open();
            }
        }

        /// <summary>
        /// Меню паузы это же нажатие не открывает: кадром раньше курсор был занят панелью (PauseMenuGate).
        /// </summary>
        private void OnEscPressed()
        {
            if (m_IsOpen.Value)
            {
                Close();
            }
        }

        private void Open()
        {
            PublishPlayback();
            m_IsOpen.Value = true;

            if (m_PlayerMoveController != null)
            {
                m_PlayerMoveController.SetMouseState(true);
            }

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        private void Close()
        {
            // Панель закрывается, но проигрывание НЕ останавливается - кассета продолжает
            // играть в фоне, пока её не остановят кнопкой паузы или она не закончится сама.
            m_IsOpen.Value = false;

            if (m_PlayerMoveController != null)
            {
                m_PlayerMoveController.SetMouseState(false);
            }

            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        public IReadOnlyList<CassetteSectionRowData> GetSections(int pageIndex)
        {
            return BuildSectionsData(m_ActivePages[pageIndex]);
        }

        public IReadOnlyList<CassettePageRowData> GetPages()
        {
            var pages = new List<CassettePageRowData>(m_ActivePages.Count);

            foreach (var page in m_ActivePages)
            {
                pages.Add(new CassettePageRowData(page.PageName, page.PageColor, BuildSectionsData(page)));
            }

            return pages;
        }

        private List<CassetteSectionRowData> BuildSectionsData(AudioTapePageSO page)
        {
            var sections = new List<CassetteSectionRowData>();

            if (page.Sections == null)
            {
                return sections;
            }

            foreach (var section in page.Sections)
            {
                if (section == null || section.Tapes == null)
                {
                    continue;
                }

                var tapeRows = new List<CassetteTapeRowData>(section.Tapes.Length);

                foreach (var tape in section.Tapes)
                {
                    if (tape == null)
                    {
                        continue;
                    }

                    bool isFound = m_Registry != null && m_Registry.IsTapeFound(tape.TapeId);
                    bool isListened = m_Registry != null && m_Registry.IsTapeListened(tape.TapeId);
                    bool isCompleted = m_Registry != null && m_Registry.IsTapeCompleted(tape.TapeId);
                    tapeRows.Add(new CassetteTapeRowData(tape.TapeId, tape.DisplayName, isFound, isListened,
                        tape.IsEvilCassette, isCompleted));
                }

                sections.Add(new CassetteSectionRowData(section.DisplayName, tapeRows));
            }

            return sections;
        }

        public void PlayTape(string tapeId)
        {
            var tape = FindTapeById(tapeId);

            if (tape == null)
            {
                return;
            }

            // Метка "НОВОЕ" снимается при первом запуске кассеты - запоминаем это в реестре (и в сохранении).
            m_Registry?.MarkTapeListened(tape.TapeId);

            if (tape.Clip == null || m_AudioSource == null)
            {
                return;
            }

            // Сначала звук нажатия/перемотки, само аудио кассеты - после асинхронной загрузки.
            m_Playback.Play(tape.Clip);
            PublishPlayback();
            m_CurrentTape.Value = tape;
        }

        public void Pause()
        {
            m_Playback.Pause();
            PublishPlayback();
        }

        public void Resume()
        {
            var tape = m_CurrentTape.Value;

            if (tape == null || tape.Clip == null)
            {
                return;
            }

            if (m_Playback.State == AudioTapePlaybackState.Paused)
            {
                m_Playback.Resume();
            }
            else if (!m_Playback.IsActive)
            {
                m_Playback.Play(tape.Clip);
            }

            PublishPlayback();
        }

        public void Seek(float progress)
        {
            // Сцену выгружают, а ползунок ещё держат: он отпускается, когда плеера уже нет.
            if (m_Playback == null)
            {
                return;
            }

            m_Playback.Seek(progress);
            PublishPlayback();

            // Ползунок могли отпустить не там, где встала кассета (самый конец, аудио не загрузилось), - вид вернёт его.
            m_Progress.ForceNotify();
        }

        public void SkipBack()
        {
            Skip(-m_SkipSeconds);
        }

        public void SkipForward()
        {
            Skip(m_SkipSeconds);
        }

        private void Skip(float seconds)
        {
            m_Playback.SeekBy(seconds);
            PublishPlayback();
        }

        private void PublishPlayback()
        {
            m_IsPlaying.Value = m_Playback.IsActive;
            m_Progress.Value = m_Playback.Progress;
        }

        private void OnDestroy()
        {
            m_Playback?.Dispose();
            m_Playback = null;
            m_IsOpen.Dispose();
            m_CurrentTape.Dispose();
            m_IsPlaying.Dispose();
            m_Progress.Dispose();
        }

        private AudioTapeDefinitionSO FindTapeById(string tapeId)
        {
            if (string.IsNullOrEmpty(tapeId))
            {
                return null;
            }

            return m_TapesById.TryGetValue(tapeId, out var tape) ? tape : null;
        }
    }
}

