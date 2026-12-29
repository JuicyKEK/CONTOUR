using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Game.Scripts.Contracts;
using Game.Scripts.LocationScene.Runtime.Data;
using Game.Scripts.LocationScene.Runtime.Interfaces;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.Basement.Controllers
{
    /// <summary>
    /// Лифт, который везёт игрока в другую локацию. Таких кабин две: в локации, откуда едут, и там, куда приезжают; обе -
    /// один и тот же префаб, разница только в полях сцены (куда едет, нужна ли кнопка, ключи сюжета).
    ///
    /// Сам лифт не едет: кнопку нажимает игрок (LiftButton), сюжет узнаёт об этом (LiftStory) и вызывает
    /// <see cref="Drive"/> реакцией сцены. Дальше:
    ///  1) двери закрываются; игрок вышел раньше - они открываются снова, поездки нет (<see cref="Cancelled"/>);
    ///  2) кабина едет, нужная локация подгружается (ILocationSceneService.TravelAsync);
    ///  3) всё загружено - лампа гаснет на долю секунды, игрок переносится в такую же кабину новой локации, и дальше едет
    ///     уже она;
    ///  4) вышло время поездки и всё загружено - кабина останавливается, двери открываются (<see cref="Arrived"/>).
    ///
    /// Двери, лампа, тряска, звук - виды: они смотрят на состояние отсюда.
    /// </summary>
    [JDIMonoController]
    public class LiftController : MonoBehaviour, IUpdateSequence
    {
        [Header("Куда едет")]
        [Tooltip("Локация, в которую везёт этот лифт.")]
        [SerializeField] private LocationDefinitionSO m_Destination;
        [Tooltip("Лифт там стоит в переходной сцене (на лестнице) - локация на другом конце этого перехода: после приезда " +
                 "она подгружается, как если бы игрок вошёл в переход пешком. Пусто - приезжают в саму локацию.")]
        [SerializeField] private LocationDefinitionSO m_PendingLocation;

        [Header("Кабина")]
        [Tooltip("Игрок в кабине, когда его ноги внутри этой коробки. Вышел из неё, пока двери закрываются, - лифт не едет.")]
        [SerializeField] private BoxCollider m_Cabin;

        [Header("Поездка")]
        [Tooltip("За сколько секунд закрываются и открываются двери.")]
        [SerializeField, Min(0.1f)] private float m_DoorsDuration = 2.2f;
        [Tooltip("Сколько секунд кабина едет: от пуска до остановки. Дольше - если локация ещё грузится.")]
        [SerializeField, Min(1f)] private float m_RideDuration = 7f;
        [Tooltip("Через сколько секунд после пуска, самое раннее, игрок переносится в другую кабину.")]
        [SerializeField, Min(0f)] private float m_MinTimeBeforeSwitch = 3f;
        [Tooltip("Сколько секунд, самое меньшее, кабина едет после переноса.")]
        [SerializeField, Min(0f)] private float m_MinTimeAfterSwitch = 2f;
        [Tooltip("На сколько секунд до и после переноса гаснет лампа.")]
        [SerializeField, Min(0f)] private float m_DarkDuration = 0.15f;
        [Tooltip("За сколько секунд кабина разгоняется и останавливается (нарастают и стихают тряска и гул).")]
        [SerializeField, Min(0.05f)] private float m_PowerDuration = 0.8f;

        [Inject] private ILocationSceneService m_LocationService;
        [Inject] private IPlayerLocator m_PlayerLocator;
        // Кабины всех загруженных сцен: во время поездки загружены обе.
        [Inject] private List<LiftController> m_Lifts;

        // Двери в сцене открыты.
        private readonly ReactiveProperty<float> m_DoorsClosed = new(0f);
        private readonly ReactiveProperty<bool> m_IsRiding = new(false);
        private readonly ReactiveProperty<bool> m_IsDark = new(false);
        private readonly Subject<Unit> m_DoorsMoved = new();
        private readonly Subject<Unit> m_Stopping = new();
        private readonly Subject<Unit> m_Cancelled = new();
        private readonly Subject<Unit> m_Departed = new();
        private readonly Subject<Unit> m_Arrived = new();

        private LiftController m_Target;
        private float m_SwitchTime;

        /// <summary>Насколько закрыты двери: 0 - открыты, 1 - закрыты.</summary>
        public ReadOnlyReactiveProperty<float> DoorsClosed => m_DoorsClosed;

        /// <summary>Двери поехали (закрываются или открываются).</summary>
        public Observable<Unit> DoorsMoved => m_DoorsMoved;

        /// <summary>Кабина едет.</summary>
        public ReadOnlyReactiveProperty<bool> IsRiding => m_IsRiding;

        /// <summary>Лампа погасла на время переноса игрока.</summary>
        public ReadOnlyReactiveProperty<bool> IsDark => m_IsDark;

        /// <summary>Кабина начала останавливаться.</summary>
        public Observable<Unit> Stopping => m_Stopping;

        /// <summary>Поездка не состоялась: игрок вышел или локация не загрузилась. Двери открываются.</summary>
        public Observable<Unit> Cancelled => m_Cancelled;

        /// <summary>Игрок уехал отсюда: дальше его везёт другая кабина.</summary>
        public Observable<Unit> Departed => m_Departed;

        /// <summary>Игрок приехал сюда: локация загружена и стала текущей, двери открылись.</summary>
        public Observable<Unit> Arrived => m_Arrived;

        /// <summary>Лифт занят: закрываются или открываются двери, идёт поездка.</summary>
        public bool IsBusy { get; private set; }

        /// <summary>Ход кабины: 0 - стоит, 1 - едет в полную силу.</summary>
        public float Power { get; private set; }

        /// <summary>Сколько секунд идёт поездка.</summary>
        public float RideTime { get; private set; }

        /// <summary>Где играет запись гула, с. Пишет вид звука, чтобы гул в другой кабине продолжился с того же места.</summary>
        public float HumTime { get; set; }

        public void CustomUpdate()
        {
            if (m_IsRiding.Value)
            {
                RideTime += Time.deltaTime;
            }

            Power = Mathf.MoveTowards(Power, m_IsRiding.Value ? 1f : 0f, Time.deltaTime / m_PowerDuration);
        }

        /// <summary>Поехать (реакция сцены, вызывает граф сюжета).</summary>
        public void Drive()
        {
            if (!IsBusy)
            {
                DriveAsync(destroyCancellationToken).Forget();
            }
        }

        public bool IsPlayerInside()
        {
            var player = m_PlayerLocator?.PlayerTransform;

            if (player == null || m_Cabin == null)
            {
                return false;
            }

            var local = m_Cabin.transform.InverseTransformPoint(player.position) - m_Cabin.center;
            var half = m_Cabin.size * 0.5f;
            return Mathf.Abs(local.x) <= half.x && Mathf.Abs(local.y) <= half.y && Mathf.Abs(local.z) <= half.z;
        }

        private async UniTaskVoid DriveAsync(CancellationToken token)
        {
            IsBusy = true;

            if (await CloseDoorsAsync(token) && await RideAsync(token))
            {
                // Дальше игрока везёт другая кабина, а эта выгружается вместе со своей локацией.
                return;
            }

            m_Cancelled.OnNext(Unit.Default);
            await OpenDoorsAsync(token);
            IsBusy = false;
        }

        /// <summary>false - игрок вышел из кабины, пока двери закрывались.</summary>
        private async UniTask<bool> CloseDoorsAsync(CancellationToken token)
        {
            m_DoorsMoved.OnNext(Unit.Default);

            while (m_DoorsClosed.Value < 1f)
            {
                if (!IsPlayerInside())
                {
                    return false;
                }

                m_DoorsClosed.Value = Mathf.MoveTowards(m_DoorsClosed.Value, 1f, Time.deltaTime / m_DoorsDuration);
                await UniTask.Yield(PlayerLoopTiming.Update, token);
            }

            return IsPlayerInside();
        }

        private async UniTask OpenDoorsAsync(CancellationToken token)
        {
            m_DoorsMoved.OnNext(Unit.Default);

            while (m_DoorsClosed.Value > 0f)
            {
                m_DoorsClosed.Value = Mathf.MoveTowards(m_DoorsClosed.Value, 0f, Time.deltaTime / m_DoorsDuration);
                await UniTask.Yield(PlayerLoopTiming.Update, token);
            }
        }

        /// <summary>false - ехать не вышло, кабина остановилась на месте.</summary>
        private async UniTask<bool> RideAsync(CancellationToken token)
        {
            HumTime = 0f;
            RideTime = 0f;
            m_IsRiding.Value = true;

            if (await m_LocationService.TravelAsync(m_Destination, m_PendingLocation, () => PrepareSwitchAsync(token), MovePlayer, token))
            {
                return true;
            }

            m_IsDark.Value = false;
            await StopAsync(token);
            return false;
        }

        private async UniTask StopAsync(CancellationToken token)
        {
            m_IsRiding.Value = false;
            m_Stopping.OnNext(Unit.Default);
            await UniTask.WaitUntil(() => Power <= 0f, cancellationToken: token);
        }

        /// <summary>Локация загружена: находим в ней другую кабину и гасим лампу. false - кабины там нет.</summary>
        private async UniTask<bool> PrepareSwitchAsync(CancellationToken token)
        {
            m_Target = FindTarget();

            if (m_Target == null)
            {
                Debug.LogError($"[Lift] В локации '{m_Destination.name}' нет лифта (LiftController) - приехать некуда.", this);
                return false;
            }

            await UniTask.WaitUntil(() => RideTime >= m_MinTimeBeforeSwitch, cancellationToken: token);
            m_IsDark.Value = true;
            await UniTask.Delay(TimeSpan.FromSeconds(m_DarkDuration), cancellationToken: token);
            return true;
        }

        private LiftController FindTarget()
        {
            foreach (var lift in m_Lifts)
            {
                if (lift != null && lift.gameObject.scene != gameObject.scene)
                {
                    return lift;
                }
            }

            return null;
        }

        /// <summary>Перенос игрока в другую кабину. В этом же кадре меняется текущая локация.</summary>
        private void MovePlayer()
        {
            LiftPassenger.Move(m_PlayerLocator.PlayerTransform, transform, m_Target.transform);
            m_Target.Receive(this);

            // Здесь тряска и гул обрываются сразу: их продолжает другая кабина.
            Power = 0f;
            m_IsRiding.Value = false;
            m_Departed.OnNext(Unit.Default);
        }

        /// <summary>Принять игрока из другой кабины: двери закрыты, поездка продолжается с того же места.</summary>
        private void Receive(LiftController source)
        {
            IsBusy = true;
            m_DoorsClosed.Value = 1f;
            RideTime = source.RideTime;
            Power = source.Power;
            HumTime = source.HumTime;
            m_SwitchTime = RideTime;
            m_IsDark.Value = true;
            m_IsRiding.Value = true;
            ArriveAsync(destroyCancellationToken).Forget();
        }

        private async UniTaskVoid ArriveAsync(CancellationToken token)
        {
            await UniTask.Delay(TimeSpan.FromSeconds(m_DarkDuration), cancellationToken: token);
            m_IsDark.Value = false;
            await UniTask.WaitUntil(() => RideTime >= m_RideDuration && RideTime - m_SwitchTime >= m_MinTimeAfterSwitch && IsWorldLoaded(),
                cancellationToken: token);
            await StopAsync(token);
            await OpenDoorsAsync(token);
            IsBusy = false;
            m_Arrived.OnNext(Unit.Default);
        }

        /// <summary>Текущая и подгружаемая локации загружены и запущены, прежняя выгрузилась.</summary>
        private bool IsWorldLoaded()
        {
            var pending = m_LocationService.PendingLocation;

            return !m_LocationService.IsSceneOperationRunning
                   && m_LocationService.IsLocationLoaded(m_LocationService.CurrentLocation.CurrentValue)
                   && (pending == null || m_LocationService.IsLocationLoaded(pending));
        }

        private void OnDestroy()
        {
            m_DoorsClosed.Dispose();
            m_IsRiding.Dispose();
            m_IsDark.Dispose();
            m_DoorsMoved.Dispose();
            m_Stopping.Dispose();
            m_Cancelled.Dispose();
            m_Departed.Dispose();
            m_Arrived.Dispose();
        }
    }
}
