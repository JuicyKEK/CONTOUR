using System;
using System.Collections.Generic;
using Game.Scripts.Contracts;
using Game.Scripts.Hiding.Runtime.Interfaces;
using Game.Scripts.NPC.Behaviours.Common;
using Game.Scripts.NPC.Behaviours.Common.Controllers;
using Game.Scripts.NPC.Runtime.Controllers;
using Game.Scripts.NPC.Runtime.Core;
using Game.Scripts.NPC.Runtime.Interfaces;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.Shadow.Controllers
{
    /// <summary>
    /// ElevatorShadow в подвале - от него прячутся (BUILD.md подвала, схема 2):
    ///  1. Бродит по всему лабиринту сам, без точек. Где игрок, не знает, но Near Share времени держится не дальше Near
    ///     Distance от него по полу (по пути, а не по прямой), остальное время уходит дальше (ShadowRoamState, ShadowNearRoam).
    ///  2. Видит (зрение типа бота: конус, дальность, луч) - погоня; слышит шум игрока (IPlayerNoise: шаги по воде, бег,
    ///     приземление) - идёт на звук шагом поиска. Игрок в шкафу (IPlayerHiding.IsHidden) не виден и не слышен.
    ///  3. Потерял - бежит туда, где видел последним, осматривается, ищет: осматривает шкафы рядом - подходит, открывает дверцу,
    ///     заглядывает, закрывает. Обычно соседние, шкаф с игроком - с шансом Player Locker Chance за один ряд; видел, как
    ///     игрок залез, - открывает именно этот (ShadowSearchState, ShadowLockerPlan, ShadowLockerInspection).
    ///  4. Нашёл в шкафу - вытаскивает к себе и убивает тем же клипом, что и догнав (NpcController.ApplyAttack; затемнение и
    ///     возврат - настройки NpcController и профиля анимаций). Догнал - убийство штатно (атака типа бота).
    ///  5. Двери комнат открывает (тип бота, Can Open Doors).
    /// Тип бота - агрессия "Фиксированное значение", агрессивный на старте; начальное и спокойное состояние - Patrol.
    /// </summary>
    [JDIMonoController]
    public class ShadowBehaviour : NpcBehaviourModule, IUpdateSequence
    {
        [Tooltip("Числа ElevatorShadow: брожение рядом с игроком, слух, осмотр, шкафы и клипы у шкафа.")]
        [SerializeField] private ShadowSettingsSO m_Settings;
        [Tooltip("Аниматор модели: по нему проверяется, есть ли клипы у шкафа (Locker_Open, Locker_Look, Locker_Close). Пусто - " +
                 "первый Animator в детях.")]
        [SerializeField] private Animator m_Animator;

        [Inject(IsOptional = true)] private IPlayerNoise m_Noise;
        [Inject(IsOptional = true)] private IPlayerHiding m_Hiding;
        [Inject(IsOptional = true)] private IPlayerHidingControl m_HidingControl;
        [Inject(IsOptional = true)] private IPlayerCapture m_Capture;
        [Inject(IsOptional = true)] private List<IHidingLocker> m_Lockers;

        private readonly CompositeDisposable m_Disposables = new();
        private ShadowSenses m_Senses;
        private ShadowNearRoam m_Roam;
        private ShadowLockerInspection m_Inspection;

        /// <summary>Сейчас не дальше Near Distance от игрока по полу (для отладки).</summary>
        public bool IsNear => m_Roam != null && m_Roam.IsNear;

        /// <summary>Путь по полу до игрока, м (для отладки; меряется раз в Check Interval).</summary>
        public float PathToPlayer => m_Roam?.PathToPlayer ?? float.MaxValue;

        /// <summary>Доля времени рядом с игроком с начала (для отладки и проверки Near Share).</summary>
        public float NearShareSoFar => m_Roam?.NearShareSoFar ?? 0f;

        /// <summary>Сколько шкафов открыл (для отладки).</summary>
        public int LockersOpened => m_Inspection?.OpenedCount ?? 0;

        /// <summary>Сколько раз открыл шкаф, где сидел игрок (для отладки).</summary>
        public int PlayerLockersOpened => m_Inspection?.PlayerLockerOpened ?? 0;

        protected override void RegisterOwnStates(NpcStateMachine stateMachine, NpcBlackboard blackboard)
        {
            if (m_Settings == null)
            {
                Debug.LogError($"[NPC] '{name}': у ElevatorShadow не заданы настройки (ShadowSettingsSO) - он ведёт себя как " +
                               "обычный бот.", this);
                return;
            }

            if (m_Animator == null)
            {
                m_Animator = GetComponentInChildren<Animator>(true);
            }

            if (m_Hiding == null || m_HidingControl == null)
            {
                Debug.LogWarning($"[NPC] '{name}': в сцене нет шкафов-укрытий (PlayerHidingController) - ElevatorShadow не знает, " +
                                 "спрятан ли игрок, и шкафы не осматривает.", this);
            }

            IReadOnlyList<IHidingLocker> lockers = m_Lockers != null ? m_Lockers : Array.Empty<IHidingLocker>();
            m_Senses = new ShadowSenses(m_Hiding, m_HidingControl, CreateHearing());
            m_Roam = new ShadowNearRoam(m_Settings);
            m_Inspection = new ShadowLockerInspection(m_Settings, m_HidingControl, m_Capture, m_Animator);
            var plan = new ShadowLockerPlan(m_Settings, lockers);

            stateMachine.Register(new ShadowRoamState(m_Senses, m_Roam, m_Settings));
            stateMachine.Register(new ShadowChaseState(m_Senses));
            stateMachine.Register(new ShadowGoToLastSeenState(m_Senses, m_Settings));
            stateMachine.Register(new ShadowPerformState(m_Senses, m_Settings.LookAroundKey));
            stateMachine.Register(new ShadowSearchState(m_Senses, plan, m_Inspection, m_HidingControl));
            Npc.LogDebug($"ElevatorShadow: шкафов в сцене {lockers.Count}");
        }

        protected override void OnDestroy()
        {
            m_Disposables.Dispose();
            base.OnDestroy();
        }

        public void CustomUpdate()
        {
            if (!isActiveAndEnabled || m_Roam == null || !Npc.IsInitialized)
            {
                return;
            }

            var player = Blackboard?.PlayerTransform;

            if (player == null || (m_Capture != null && m_Capture.IsCaptured))
            {
                return;
            }

            m_Roam.Tick(Blackboard.Agent, transform.position, player, Time.deltaTime);
        }

        private INpcHearing CreateHearing()
        {
            if (!m_Settings.HearingEnabled)
            {
                return null;
            }

            if (m_Noise == null)
            {
                Debug.LogWarning($"[NPC] '{name}': в сцене нет шума игрока (IPlayerNoise) - ElevatorShadow игрока не слышит.", this);
                return null;
            }

            return new NpcHearing(m_Noise, transform, m_Settings.HearingMaxHeight).AddTo(m_Disposables);
        }
    }
}
