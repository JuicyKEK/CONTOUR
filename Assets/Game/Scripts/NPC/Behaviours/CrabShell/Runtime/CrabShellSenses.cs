using System;
using System.Collections.Generic;
using AZE.AdvancedFirstPerson;
using Game.Scripts.Audio.Footsteps;
using Game.Scripts.Contracts;
using Game.Scripts.NPC.Behaviours.Common;
using Game.Scripts.NPC.Runtime.Controllers;
using Game.Scripts.NPC.Runtime.Core;
using Game.Scripts.NPC.Runtime.Interfaces;
using R3;
using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.CrabShell
{
    /// <summary>
    /// Что CrabShell знает об игроке.
    ///  - Лёжа глыбой (TryNotice): видит стоящего игрока ближе Near Sight Distance в любую сторону, если между ними ничего нет;
    ///    слышит обычный шаг ближе Walk Hear Distance и бег - по шуму игрока (IPlayerNoise). Присевшего не видит и не слышит.
    ///  - На ногах: штатное зрение типа бота (конус, дальность, луч) и тот же слух (TryHear).
    ///  - Игрок в шкафу (IPlayerHiding.IsHidden) не виден и не слышен: как у ElevatorShadow, в начале тика состояния ответ штатного
    ///    зрения поправляется (Begin), в конце возвращается (End).
    ///  - Пока игрока держит другой монстр или у него отнято управление (осмотр, рычаг), глыба его не замечает (IsPlayerOut).
    ///  - Его место (Area, коллайдеры NpcSearchArea): игрок вне его - бот за ним не идёт (IsInside).
    /// </summary>
    public sealed class CrabShellSenses : IDisposable
    {
        private const float NeverSeenSeconds = 100000f;
        // Сколько секунд услышанный шаг ждёт ответа (как у NpcHearing).
        private const float FreshSeconds = 0.25f;
        // Присел: капсула игрока ниже такой доли роста стоя (как у FleshSight).
        private const float CrouchedHeightShare = 0.75f;
        // Луч лёжа - к груди игрока: такая доля его капсулы от низа.
        private const float ChestShare = 0.7f;
        // Точка в его месте: ноги игрока, поднятые на столько метров, внутри коллайдера места. Выше коллайдера (лестница в контору,
        // контора) или ниже (другой уровень) - вне места.
        private const float FloorLift = 0.5f;
        private const float InsideTolerance = 0.01f;

        private static readonly RaycastHit[] s_Hits = new RaycastHit[16];

        private readonly CrabShellSettingsSO m_Settings;
        private readonly Transform m_Self;
        private readonly IPlayerHiding m_Hiding;
        private readonly IPlayerCapture m_Capture;
        private readonly INpcHearing m_Noise;
        private readonly List<Collider> m_Area = new();
        private readonly PlayerControlTakenCheck m_ControlTaken;
        private readonly IDisposable m_StepSubscription;
        private Vector3 m_StepPlace;
        private float m_StepTime = -NeverSeenSeconds;
        private bool m_HasStep;
        private bool m_IsCorrected;
        private bool m_IsTracked;
        private Vector3 m_LastKnown;
        private bool m_HasLastKnown;
        private float m_LastSeenTime = -NeverSeenSeconds;
        private Transform m_CachedPlayer;
        private CharacterController m_PlayerBody;
        private PlayerMovementStateMachine m_PlayerMovement;
        private float m_StandingHeight;

        /// <param name="noise">Слух по шуму игрока (бег). Null - бега не слышит.</param>
        /// <param name="steps">Шаги игрока (обычный шаг). Null - шага не слышит.</param>
        /// <param name="area">Его место. Null - границы нет.</param>
        public CrabShellSenses(CrabShellSettingsSO settings, Transform self, IPlayerHiding hiding, IPlayerCapture capture, INpcHearing noise,
            IPlayerSteps steps, NpcSearchArea area, PlayerControlTakenCheck controlTaken)
        {
            m_Settings = settings;
            m_Self = self;
            m_Hiding = hiding;
            m_Capture = capture;
            m_Noise = noise;
            if (area != null)
            {
                m_Area.AddRange(area.Colliders);
            }

            m_ControlTaken = controlTaken;
            m_StepSubscription = steps?.Stepped.Subscribe(OnStepped);
        }

        public bool IsPlayerHidden => m_Hiding != null && m_Hiding.IsHidden.CurrentValue;

        /// <summary>Игрока сейчас нельзя заметить: он в шкафу, его держит другой монстр или у него отнято управление.</summary>
        public bool IsPlayerOut => IsPlayerHidden || (m_Capture != null && m_Capture.IsCaptured) || (m_ControlTaken != null && m_ControlTaken.IsMet);

        /// <summary>Точка (ноги игрока) в его месте, с высотой: выше или ниже коллайдеров места - вне его. Области нет - везде.</summary>
        public bool IsInside(Vector3 point)
        {
            if (m_Area.Count == 0)
            {
                return true;
            }

            for (int i = 0; i < m_Area.Count; i++)
            {
                var collider = m_Area[i];

                if (collider == null)
                {
                    continue;
                }

                var lifted = point + Vector3.up * FloorLift;

                if ((collider.ClosestPoint(lifted) - lifted).sqrMagnitude <= InsideTolerance * InsideTolerance)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Игрок ушёл из его места.</summary>
        public bool IsPlayerOutside(NpcBlackboard blackboard) => blackboard.PlayerTransform != null && !IsInside(blackboard.PlayerTransform.position);

        public void Begin(NpcBlackboard blackboard)
        {
            m_IsCorrected = false;

            if (!IsPlayerHidden || !blackboard.CanSeePlayer)
            {
                return;
            }

            m_IsCorrected = true;
            blackboard.CanSeePlayer = false;
            blackboard.LastKnownPlayerPosition = m_LastKnown;
            blackboard.HasLastKnownPlayerPosition = m_IsTracked && m_HasLastKnown;
            blackboard.TimeSincePlayerLastSeen = Time.time - m_LastSeenTime;
        }

        public void End(NpcBlackboard blackboard)
        {
            if (blackboard.CanSeePlayer)
            {
                m_LastSeenTime = Time.time;
            }

            m_LastKnown = blackboard.LastKnownPlayerPosition;
            m_HasLastKnown = blackboard.HasLastKnownPlayerPosition;
            m_IsTracked = true;

            if (m_IsCorrected)
            {
                blackboard.CanSeePlayer = true;
                m_IsCorrected = false;
            }
        }

        /// <summary>
        /// Лёжа глыбой: увидел стоящего игрока рядом или услышал. Место - в LastKnownPlayerPosition. Игрока нельзя заметить
        /// (IsPlayerOut) - false; услышанное при этом забывается.
        /// </summary>
        public bool TryNotice(NpcBlackboard blackboard, out string how)
        {
            how = null;

            if (IsPlayerOut)
            {
                ForgetSounds();
                return false;
            }

            var player = blackboard.PlayerTransform;

            if (player != null && IsInside(player.position) && SeesStandingNear(player))
            {
                Remember(blackboard, player.position);
                how = "увидел рядом";
                return true;
            }

            if (TryHearPlace(out var place))
            {
                Remember(blackboard, place);
                how = "услышал";
                return true;
            }

            return false;
        }

        /// <summary>На ногах: услышал игрока (не видя его). Место - в LastKnownPlayerPosition.</summary>
        public bool TryHear(NpcBlackboard blackboard)
        {
            if (IsPlayerOut || blackboard.CanSeePlayer)
            {
                ForgetSounds();
                return false;
            }

            if (!TryHearPlace(out var place))
            {
                return false;
            }

            Remember(blackboard, place);
            return true;
        }

        public void Dispose()
        {
            m_StepSubscription?.Dispose();
        }

        private static void Remember(NpcBlackboard blackboard, Vector3 place)
        {
            blackboard.LastKnownPlayerPosition = place;
            blackboard.HasLastKnownPlayerPosition = true;
        }

        private bool TryHearPlace(out Vector3 place)
        {
            bool heardStep = m_HasStep && Time.time - m_StepTime <= FreshSeconds;
            place = m_StepPlace;
            m_HasStep = false;

            if (m_Noise != null && m_Noise.TryHear(out var noisePlace))
            {
                place = noisePlace;
                return IsInside(place);
            }

            return heardStep && IsInside(place);
        }

        private void ForgetSounds()
        {
            m_HasStep = false;
            m_Noise?.TryHear(out _);
        }

        private void OnStepped(PlayerStep step)
        {
            // Бот ни разу не включался - Unity не вызывает ему OnDestroy (как у NpcHearing).
            if (m_Self == null)
            {
                Dispose();
                return;
            }

            if (step.Gait != PlayerGait.Walk)
            {
                return;
            }

            var offset = step.Position - m_Self.position;

            if (Mathf.Abs(offset.y) > m_Settings.FloorHeight)
            {
                return;
            }

            offset.y = 0f;
            float distance = m_Settings.WalkHearDistance;

            if (offset.sqrMagnitude > distance * distance)
            {
                return;
            }

            m_StepPlace = step.Position;
            m_StepTime = Time.time;
            m_HasStep = true;
        }

        // Лёжа: стоящий игрок ближе Near Sight Distance и между ними пусто.
        private bool SeesStandingNear(Transform player)
        {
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
            var toTarget = target - eye;
            float length = toTarget.magnitude;

            if (length < 0.01f)
            {
                return true;
            }

            int count = Physics.RaycastNonAlloc(eye, toTarget / length, s_Hits, length, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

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

        private bool IsCrouched(Transform player)
        {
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
    }
}
