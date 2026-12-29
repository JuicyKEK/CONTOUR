using Game.Scripts.InteractionHints;
using Game.Scripts.LocationScene.Runtime.Data;
using Game.Scripts.LocationScene.Runtime.Interfaces;
using Game.Scripts.Workshop.Runtime.Data;
using GBS;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.Scripts.Workshop.Controllers
{
    /// <summary>
    /// Дверь на границе загрузки: отперта, только когда сюжет разрешил (флаг) и загружены локации и переходы, без которых за
    /// дверью пустота. Локация выгрузилась - дверь закрывается сама. Положение двери следует из флага и загрузки, поэтому сохранять
    /// его не нужно: DoorStateSaver на такую дверь не вешать.
    /// Вешается на тот же объект, что и InteractionDoor. Подсказка рядом (InteractionHint) видна, только пока не разрешил
    /// сюжет; пока идёт загрузка, об этом говорит вид (PassReaderView).
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(130)]
    public class LoadingDoor : MonoBehaviour, ISequence, IUpdateSequence, IInteractionHintCondition
    {
        [SerializeField] private InteractionDoor m_Door;

        [Tooltip("Флаг сюжета, без которого дверь заперта. Пусто - ждёт только загрузку.")]
        [SerializeField, StoryKey(StoryKeyKind.Flag)] private string m_RequiredFlag;

        [Tooltip("Локации, которые должны быть загружены, чтобы дверь открывалась.")]
        [SerializeField] private LocationDefinitionSO[] m_Locations = System.Array.Empty<LocationDefinitionSO>();

        [Tooltip("Переходы, чьи сцены должны быть загружены, чтобы дверь открывалась (за дверью сразу начинается переход). Необязательно.")]
        [SerializeField] private LocationTransitionDefinitionSO[] m_Transitions = System.Array.Empty<LocationTransitionDefinitionSO>();

        // В сцене без ядра игры ни сюжета, ни загрузчика нет: ждать нечего.
        [Inject(IsOptional = true)] private IStoryState m_State;
        [Inject(IsOptional = true)] private ILocationSceneService m_LocationService;

        private readonly ReactiveProperty<LoadingDoorStatus> m_Status = new(LoadingDoorStatus.Locked);

        public ReadOnlyReactiveProperty<LoadingDoorStatus> Status => m_Status;

        public void MethodInit()
        {
        }

        public void MethodStart()
        {
            m_Status.Value = GetStatus();
            m_Door.RestoreState(false, m_Status.Value != LoadingDoorStatus.Ready);
        }

        public void CustomUpdate()
        {
            // Какая локация подгружается, загрузчик событием не сообщает, поэтому - каждый кадр.
            Refresh();
        }

        /// <summary>Проверить прямо сейчас, не дожидаясь кадра: флаг только что изменился.</summary>
        public void Refresh()
        {
            var status = GetStatus();

            if (status == m_Status.Value)
            {
                return;
            }

            bool wasReady = m_Status.Value == LoadingDoorStatus.Ready;
            m_Status.Value = status;

            if (status == LoadingDoorStatus.Ready)
            {
                Unlock();
            }
            else if (wasReady)
            {
                m_Door.SlamShutAndLock();
            }
        }

        public bool CanShowHint()
        {
            return m_Status.Value == LoadingDoorStatus.Locked;
        }

        private void Unlock()
        {
            m_Door.GetState(out _, out bool isLocked);

            if (isLocked)
            {
                m_Door.Lock();
            }
        }

        private LoadingDoorStatus GetStatus()
        {
            if (m_State != null && !string.IsNullOrEmpty(m_RequiredFlag) && !m_State.GetFlag(m_RequiredFlag))
            {
                return LoadingDoorStatus.Locked;
            }

            if (m_LocationService == null)
            {
                return LoadingDoorStatus.Ready;
            }

            var status = LoadingDoorStatus.Ready;

            foreach (var location in m_Locations)
            {
                if (location == null || m_LocationService.IsLocationLoaded(location))
                {
                    continue;
                }

                if (location != m_LocationService.CurrentLocation.CurrentValue && location != m_LocationService.PendingLocation)
                {
                    return LoadingDoorStatus.Closed;
                }

                status = LoadingDoorStatus.Loading;
            }

            foreach (var transition in m_Transitions)
            {
                if (transition == null || SceneManager.GetSceneByPath(transition.ScenePath).isLoaded)
                {
                    continue;
                }

                // Сцена перехода грузится вместе с любой из двух его локаций.
                if (!transition.Connects(m_LocationService.CurrentLocation.CurrentValue) && !transition.Connects(m_LocationService.PendingLocation))
                {
                    return LoadingDoorStatus.Closed;
                }

                status = LoadingDoorStatus.Loading;
            }

            return status;
        }

        private void Reset()
        {
            m_Door = GetComponent<InteractionDoor>();
        }

        private void OnDestroy()
        {
            m_Status.Dispose();
        }
    }
}
