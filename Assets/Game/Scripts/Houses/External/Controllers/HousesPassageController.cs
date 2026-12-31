using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Game.Scripts.Contracts;
using Game.Scripts.Houses.Runtime.Core;
using Game.Scripts.LocationScene.Runtime.Data;
using Game.Scripts.LocationScene.Runtime.Interfaces;
using GBS;
using JuicyDI.Attributes;
using UnityEngine;

namespace Game.Scripts.Houses.Controllers
{
    /// <summary>
    /// Проход из каморки в подвешенные дома. Каморка стоит в переходной сцене, поэтому остаётся на месте, когда столовая за
    /// спиной выгружается. Ключ и двери - дело сюжета; граф вызывает <see cref="Go"/> реакцией сцены, дальше:
    ///  1) задняя дверь захлопывается и запирается; игрок успел выйти - она отпирается, перехода нет;
    ///  2) подгружаются дома, они становятся текущей локацией, столовая выгружается (ILocationSceneService.TravelAsync);
    ///  3) всё загружено и выгружено - сигнал сюжету, и он открывает дверь впереди (<see cref="OpenFrontDoor"/>).
    /// Позже заднюю дверь держит запертой LoadingDoor: за ней больше нет столовой.
    /// </summary>
    [JDIMonoController]
    public class HousesPassageController : MonoBehaviour
    {
        [Tooltip("Локация, в которую ведёт проход.")]
        [SerializeField] private LocationDefinitionSO m_Destination;

        [Header("Каморка")]
        [Tooltip("Игрок в каморке, когда его ноги внутри этой коробки. От задней двери коробка отступает: створке нужно место.")]
        [SerializeField] private BoxCollider m_Room;
        [Tooltip("Дверь за спиной: захлопывается и запирается.")]
        [SerializeField] private InteractionDoor m_BackDoor;
        [Tooltip("Дверь в дома. Отпирает её LoadingDoor, когда дома загружены; здесь она только открывается.")]
        [SerializeField] private InteractionDoor m_FrontDoor;
        [Tooltip("Сколько секунд захлопывается дверь за спиной. Потом ещё раз проверяется, что игрок внутри.")]
        [SerializeField, Min(0f)] private float m_SlamDuration = 0.3f;
        [Tooltip("Сколько секунд, самое меньшее, игрок заперт: от хлопка до сигнала, что можно открывать. Дольше - если дома ещё " +
                 "грузятся.")]
        [SerializeField, Min(0f)] private float m_MinDuration = 3f;

        [Header("Что сообщать")]
        [Tooltip("Дома загружены, столовая выгружена.")]
        [SerializeField, StoryKey(StoryKeyKind.Signal)] private string m_DoneSignal;
        [Tooltip("Перехода не было: игрок вышел из каморки или дома не загрузились.")]
        [SerializeField, StoryKey(StoryKeyKind.Signal)] private string m_CancelledSignal;

        [Inject] private ILocationSceneService m_LocationService;
        [Inject] private IPlayerLocator m_PlayerLocator;
        [Inject] private IStoryState m_State;

        /// <summary>Идёт переход: дверь за спиной закрывается, сцены грузятся и выгружаются.</summary>
        public bool IsBusy { get; private set; }

        /// <summary>Перейти в дома (реакция сцены, вызывает граф сюжета).</summary>
        public void Go()
        {
            if (!IsBusy)
            {
                GoAsync(destroyCancellationToken).Forget();
            }
        }

        /// <summary>
        /// Открыть дверь в дома (реакция сцены). Заперта или уже открыта - ничего: игра могла продолжиться с этого шага, когда
        /// игрок в другом месте.
        /// </summary>
        public void OpenFrontDoor()
        {
            m_FrontDoor.GetState(out bool isOpen, out bool isLocked);

            if (!isOpen && !isLocked)
            {
                m_FrontDoor.Interact();
            }
        }

        private async UniTaskVoid GoAsync(CancellationToken token)
        {
            IsBusy = true;

            // Граф мог продолжиться с этого шага сразу после загрузки: пока игра стартует, переезжать нельзя.
            await UniTask.WaitUntil(() => m_LocationService.IsGameStarted, cancellationToken: token);

            bool isDone = m_LocationService.CurrentLocation.CurrentValue == m_Destination || await TravelAsync(token);

            if (!isDone)
            {
                UnlockBackDoor();
            }

            IsBusy = false;
            m_State.RaiseSignal(isDone ? m_DoneSignal : m_CancelledSignal);
        }

        /// <summary>false - игрок не в каморке или дома не загрузились; столовая тогда на месте.</summary>
        private async UniTask<bool> TravelAsync(CancellationToken token)
        {
            if (!IsPlayerInside())
            {
                return false;
            }

            float startTime = Time.time;
            m_BackDoor.SlamShutAndLock();
            await UniTask.Delay(TimeSpan.FromSeconds(m_SlamDuration), cancellationToken: token);

            // Переносить игрока не нужно: каморка остаётся вокруг него.
            if (!IsPlayerInside() ||
                !await m_LocationService.TravelAsync(m_Destination, null, () => UniTask.FromResult(IsPlayerInside()), null, token))
            {
                return false;
            }

            await UniTask.WaitUntil(() => !m_LocationService.IsSceneOperationRunning && Time.time - startTime >= m_MinDuration,
                cancellationToken: token);
            return true;
        }

        private bool IsPlayerInside()
        {
            var player = m_PlayerLocator.PlayerTransform;
            return player != null && BoxArea.Contains(m_Room, player.position);
        }

        private void UnlockBackDoor()
        {
            m_BackDoor.GetState(out _, out bool isLocked);

            if (isLocked)
            {
                m_BackDoor.Lock();
            }
        }
    }
}
