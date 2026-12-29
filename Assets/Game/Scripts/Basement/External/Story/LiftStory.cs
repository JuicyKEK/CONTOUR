using Game.Scripts.Basement.Controllers;
using Game.Scripts.LocationScene.Runtime.Interfaces;
using GBS;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.Basement.Story
{
    /// <summary>
    /// Сообщает сюжету, что происходит с лифтом: кнопка поставлена (флаг), нажали, игрок вышел, уехал, приехал (сигналы).
    /// Ехать лифту велит граф - реакцией сцены (StorySceneReactions на этом же объекте вызывает LiftController.Drive).
    /// Пустой ключ - об этом не сообщается.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(150)]
    public class LiftStory : MonoBehaviour, ISequence
    {
        [SerializeField] private LiftController m_Lift;
        [SerializeField] private LiftButton m_Button;
        [SerializeField] private LiftButtonSocket m_Socket;

        [Header("Что сообщать")]
        [Tooltip("Флаг: кнопка на панели стоит.")]
        [SerializeField, StoryKey(StoryKeyKind.Flag)] private string m_InstalledFlag;
        [Tooltip("Игрок в кабине нажал кнопку.")]
        [SerializeField, StoryKey(StoryKeyKind.Signal)] private string m_PressedSignal;
        [Tooltip("Поездка не состоялась: игрок вышел, пока двери закрывались. Граф снова ждёт нажатия.")]
        [SerializeField, StoryKey(StoryKeyKind.Signal)] private string m_CancelledSignal;
        [Tooltip("Игрок уехал отсюда.")]
        [SerializeField, StoryKey(StoryKeyKind.Signal)] private string m_DepartedSignal;
        [Tooltip("Игрок приехал сюда: локация стала текущей, двери открылись. Игра началась прямо в кабине (загрузка с точки в " +
                 "лифте, запуск сцены отдельно) - сообщается сразу.")]
        [SerializeField, StoryKey(StoryKeyKind.Signal)] private string m_ArrivedSignal;

        // В сцене без ядра игры сюжета и загрузчика нет.
        [Inject(IsOptional = true)] private IStoryState m_State;
        [Inject(IsOptional = true)] private ILocationSceneService m_LocationService;

        private readonly CompositeDisposable m_Disposables = new();

        public void MethodInit()
        {
        }

        public void MethodStart()
        {
            if (m_State == null)
            {
                return;
            }

            if (!string.IsNullOrEmpty(m_InstalledFlag))
            {
                m_Socket.IsInstalled.Subscribe(isInstalled => m_State.SetFlag(m_InstalledFlag, isInstalled)).AddTo(m_Disposables);
            }

            Bind(m_Button.Pressed, m_PressedSignal);
            Bind(m_Lift.Cancelled, m_CancelledSignal);
            Bind(m_Lift.Departed, m_DepartedSignal);
            Bind(m_Lift.Arrived, m_ArrivedSignal);

            if (m_LocationService != null && !m_LocationService.IsGameStarted && m_Lift.IsPlayerInside())
            {
                m_State.RaiseSignal(m_ArrivedSignal);
            }
        }

        private void Bind(Observable<Unit> happened, string signal)
        {
            // Пустой ключ StoryState пропускает сам.
            happened.Subscribe(_ => m_State.RaiseSignal(signal)).AddTo(m_Disposables);
        }

        private void OnDestroy()
        {
            m_Disposables.Dispose();
        }
    }
}
