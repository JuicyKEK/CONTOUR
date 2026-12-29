using System;
using System.Collections.Generic;
using AZE.AdvancedFirstPerson;
using Game.Scripts.Audio.Footsteps;
using Game.Scripts.Contracts;
using Game.Scripts.NPC.Behaviours.Common;
using Game.Scripts.NPC.Runtime.Core;
using R3;
using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.PoolManager
{
    /// <summary>
    /// Что PoolManager знает об игроке и о шуме вокруг. Почти слепой, хорошо слышит.
    ///  - Шаги игрока (IPlayerSteps): обычный шаг, вприсядку, бег, приземление - каждый на своё расстояние (настройки); шум игрока
    ///    (IPlayerNoise, например вода под ногами) - на его радиус, если он больше. Стены звук не глушат.
    ///  - Шум мира (IPoolManagerNoise: вентили, радио): слышит, пока звучит и он ближе его радиуса. Приманка (радио) - отдельно.
    ///  - Видит только стоящего игрока вплотную (Near Sight Distance) и если между ними пусто. Штатное зрение типа поправляется так
    ///    же (Begin/End): присевший, в шкафу, без управления - не виден.
    ///  - Игрок в шкафу, без управления (осмотр, чтение) или схвачен - не слышен и не виден (IsPlayerOut), услышанное забывается.
    /// </summary>
    public sealed class PoolManagerSenses : IDisposable
    {
        private const float NeverSeconds = 100000f;
        // Сколько секунд услышанный шаг ждёт ответа (как у NpcHearing).
        private const float FreshSeconds = 0.25f;
        // Присел: капсула игрока ниже такой доли роста стоя (как у FleshSight).
        private const float CrouchedHeightShare = 0.75f;
        // Луч зрения - к груди игрока: такая доля его капсулы от низа.
        private const float ChestShare = 0.7f;

        private static readonly RaycastHit[] s_Hits = new RaycastHit[16];

        private readonly PoolManagerSettingsSO m_Settings;
        private readonly Transform m_Self;
        private readonly IPlayerHiding m_Hiding;
        private readonly IPlayerCapture m_Capture;
        private readonly PlayerControlTakenCheck m_ControlTaken;
        private readonly List<IPoolManagerNoise> m_Noises = new();
        private readonly IDisposable m_StepSubscription;
        private readonly IDisposable m_NoiseSubscription;
        private Vector3 m_HeardPlace;
        private float m_HeardTime = -NeverSeconds;
        private bool m_HasHeard;
        private bool m_IsCorrected;
        private Vector3 m_LastKnown;
        private bool m_HasLastKnown;
        private bool m_IsTracked;
        private Transform m_CachedPlayer;
        private CharacterController m_PlayerBody;
        private PlayerMovementStateMachine m_PlayerMovement;
        private float m_StandingHeight;
        private Func<float> m_Clock;

        /// <param name="steps">Шаги игрока. Null - шагов не слышит.</param>
        /// <param name="noise">Шум игрока. Null - только шаги.</param>
        /// <param name="noises">Шум мира (вентили, радио).</param>
        public PoolManagerSenses(PoolManagerSettingsSO settings, Transform self, IPlayerHiding hiding, IPlayerCapture capture,
            PlayerControlTakenCheck controlTaken, IPlayerSteps steps, IPlayerNoise noise, IEnumerable<IPoolManagerNoise> noises)
        {
            m_Settings = settings;
            m_Self = self;
            m_Hiding = hiding;
            m_Capture = capture;
            m_ControlTaken = controlTaken;

            if (noises != null)
            {
                foreach (var source in noises)
                {
                    if (source != null)
                    {
                        m_Noises.Add(source);
                    }
                }
            }

            m_StepSubscription = steps?.Stepped.Subscribe(step => HearStep(step.Gait, step.Position));
            m_NoiseSubscription = noise?.Made.Subscribe(made => HearPlayerNoise(made.Position, made.Radius));
        }

        /// <summary>Время для слуха и памяти, с (Time.time; проверка без Play задаёт свои часы - SetClock).</summary>
        public float Now => m_Clock != null ? m_Clock() : Time.time;

        /// <summary>Свои часы (проверка без Play); null - Time.time.</summary>
        public void SetClock(Func<float> clock)
        {
            m_Clock = clock;
        }

        public bool IsPlayerHidden => m_Hiding != null && m_Hiding.IsHidden.CurrentValue;

        /// <summary>Игрок схвачен (этим ботом или другим монстром).</summary>
        public bool IsPlayerCaptured => m_Capture != null && m_Capture.IsCaptured;

        /// <summary>У игрока отнято управление: осмотр, чтение, рычаг, шкаф.</summary>
        public bool IsControlTaken => m_ControlTaken != null && m_ControlTaken.IsMet;

        /// <summary>Игрока сейчас нельзя заметить: в шкафу, схвачен или без управления.</summary>
        public bool IsPlayerOut => IsPlayerHidden || IsPlayerCaptured || IsControlTaken;

        /// <summary>Шум мира, по которому он идёт.</summary>
        public IReadOnlyList<IPoolManagerNoise> Noises => m_Noises;

        /// <summary>Шаг игрока (вызывает подписка на IPlayerSteps; тест зовёт сам).</summary>
        public void HearStep(PlayerGait gait, Vector3 place)
        {
            // Бот ни разу не включался - Unity не вызывает ему OnDestroy, и отписать его после выгрузки сцены некому.
            if (m_Self == null)
            {
                Dispose();
                return;
            }

            HearAt(place, GaitDistance(gait));
        }

        /// <summary>Шум игрока с радиусом (IPlayerNoise; тест зовёт сам).</summary>
        public void HearPlayerNoise(Vector3 place, float radius)
        {
            if (m_Self == null)
            {
                Dispose();
                return;
            }

            HearAt(place, radius);
        }

        /// <summary>
        /// Услышал игрока только что: place - где. На один звук отвечает один раз. Игрока нельзя заметить - false, услышанное
        /// забывается.
        /// </summary>
        public bool TryHearPlayer(out Vector3 place)
        {
            place = m_HeardPlace;
            bool isFresh = m_HasHeard && Now - m_HeardTime <= FreshSeconds;
            m_HasHeard = false;
            return isFresh && !IsPlayerOut;
        }

        /// <summary>Услышал игрока и запомнил место в LastKnownPlayerPosition.</summary>
        public bool TryHearPlayer(NpcBlackboard blackboard)
        {
            if (!TryHearPlayer(out var place))
            {
                return false;
            }

            Remember(blackboard, place);
            return true;
        }

        /// <summary>Самый громкий из звучащих сейчас шумов мира, которые он слышит (не приманка); null - тихо.</summary>
        public IPoolManagerNoise LoudestNoise(Vector3 from)
        {
            return Pick(from, false);
        }

        /// <summary>Звучащая приманка (радио), которую он слышит; null - нет.</summary>
        public IPoolManagerNoise ActiveLure(Vector3 from)
        {
            return Pick(from, true);
        }

        /// <summary>Видит игрока: стоящего, ближе Near Sight Distance, между ними пусто, и его можно заметить.</summary>
        public bool SeesNear(Transform player)
        {
            if (player == null || IsPlayerOut)
            {
                return false;
            }

            var offset = player.position - m_Self.position;

            if (Mathf.Abs(offset.y) > m_Settings.FloorHeight)
            {
                return false;
            }

            offset.y = 0f;
            float distance = m_Settings.NearSightDistance;

            if (offset.sqrMagnitude > distance * distance || IsCrouched(player))
            {
                return false;
            }

            var eye = m_Self.position + Vector3.up * m_Settings.EyeHeight;
            var target = m_PlayerBody != null && m_PlayerBody.enabled
                ? new Vector3(player.position.x, m_PlayerBody.bounds.min.y + m_PlayerBody.bounds.size.y * ChestShare, player.position.z)
                : player.position + Vector3.up * 1.2f;
            return IsClear(eye, target, player);
        }

        /// <summary>
        /// В начале тика состояния: штатное зрение типа не видит игрока, которого нельзя заметить, и присевшего (почти слепой).
        /// </summary>
        public void Begin(NpcBlackboard blackboard)
        {
            m_IsCorrected = false;
            var player = blackboard.PlayerTransform;

            if (!blackboard.CanSeePlayer || player == null || !IsPlayerOut && !IsCrouched(player))
            {
                return;
            }

            m_IsCorrected = true;
            blackboard.CanSeePlayer = false;
            blackboard.LastKnownPlayerPosition = m_LastKnown;
            blackboard.HasLastKnownPlayerPosition = m_IsTracked && m_HasLastKnown;
        }

        /// <summary>В конце тика: вернуть штатному зрению его ответ.</summary>
        public void End(NpcBlackboard blackboard)
        {
            m_LastKnown = blackboard.LastKnownPlayerPosition;
            m_HasLastKnown = blackboard.HasLastKnownPlayerPosition;
            m_IsTracked = true;

            if (m_IsCorrected)
            {
                blackboard.CanSeePlayer = true;
                m_IsCorrected = false;
            }
        }

        /// <summary>Игрок присел (капсула ниже трёх четвертей роста стоя).</summary>
        public bool IsCrouched(Transform player)
        {
            if (player == null)
            {
                return false;
            }

            if (m_CachedPlayer != player)
            {
                m_CachedPlayer = player;
                m_PlayerBody = player.GetComponentInParent<CharacterController>();
                m_PlayerMovement = player.GetComponentInParent<PlayerMovementStateMachine>();
                m_StandingHeight = 0f;
            }

            if (m_PlayerBody == null || !m_PlayerBody.enabled)
            {
                return false;
            }

            float standing = m_PlayerMovement != null ? m_PlayerMovement.GetStandingHeight() : 0f;
            m_StandingHeight = standing > 0f ? standing : Mathf.Max(m_StandingHeight, m_PlayerBody.height);
            return m_PlayerBody.height < m_StandingHeight * CrouchedHeightShare;
        }

        public static void Remember(NpcBlackboard blackboard, Vector3 place)
        {
            blackboard.LastKnownPlayerPosition = place;
            blackboard.HasLastKnownPlayerPosition = true;
        }

        /// <summary>Забыть услышанное (игрока нельзя заметить, бот занят).</summary>
        public void Forget()
        {
            m_HasHeard = false;
        }

        public void Dispose()
        {
            m_StepSubscription?.Dispose();
            m_NoiseSubscription?.Dispose();
        }

        private float GaitDistance(PlayerGait gait)
        {
            switch (gait)
            {
                case PlayerGait.Sprint:
                    return m_Settings.SprintHearDistance;
                case PlayerGait.Crouch:
                    return m_Settings.CrouchHearDistance;
                case PlayerGait.Landing:
                    return m_Settings.LandingHearDistance;
                default:
                    return m_Settings.WalkHearDistance;
            }
        }

        private void HearAt(Vector3 place, float distance)
        {
            if (distance <= 0f || !IsWithin(place, distance))
            {
                return;
            }

            m_HeardPlace = place;
            m_HeardTime = Now;
            m_HasHeard = true;
        }

        private bool IsWithin(Vector3 place, float distance)
        {
            var offset = place - m_Self.position;

            if (Mathf.Abs(offset.y) > m_Settings.FloorHeight)
            {
                return false;
            }

            offset.y = 0f;
            return offset.sqrMagnitude <= distance * distance;
        }

        private IPoolManagerNoise Pick(Vector3 from, bool lure)
        {
            IPoolManagerNoise best = null;
            float bestRadius = 0f;

            for (int i = 0; i < m_Noises.Count; i++)
            {
                var source = m_Noises[i];

                if (source == null || source.IsLure != lure || !source.IsSounding)
                {
                    continue;
                }

                var offset = source.Position - from;
                offset.y = 0f;

                if (offset.sqrMagnitude > source.Radius * source.Radius || source.Radius <= bestRadius)
                {
                    continue;
                }

                best = source;
                bestRadius = source.Radius;
            }

            return best;
        }

        private bool IsClear(Vector3 from, Vector3 to, Transform player)
        {
            var toTarget = to - from;
            float length = toTarget.magnitude;

            if (length < 0.01f)
            {
                return true;
            }

            var physics = m_Self.gameObject.scene.GetPhysicsScene();
            int count = physics.Raycast(from, toTarget / length, s_Hits, length, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

            for (int i = 0; i < count; i++)
            {
                var hit = s_Hits[i].collider.transform;

                if (!hit.IsChildOf(m_Self) && !hit.IsChildOf(player) && !player.IsChildOf(hit))
                {
                    return false;
                }
            }

            return true;
        }
    }
}
