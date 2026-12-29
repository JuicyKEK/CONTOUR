using Game.Scripts.Contracts;
using Game.Scripts.Hiding.Runtime.Interfaces;
using Game.Scripts.NPC.Runtime.Core;
using Game.Scripts.NPC.Runtime.Interfaces;
using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.Shadow
{
    /// <summary>
    /// Зрение и слух ElevatorShadow поверх штатного зрения (конус, дальность, луч). Игрок в шкафу (IPlayerHiding.IsHidden) не
    /// виден и не слышен. Видел, как игрок залезает в шкаф, - запоминает этот шкаф (осмотрит именно его). Как у Flesh_3:
    /// в начале тика состояния ответ штатного зрения поправляется (Begin), в конце возвращается (End), чтобы журнал бота не
    /// писал каждый кадр «видит игрока».
    /// </summary>
    public sealed class ShadowSenses
    {
        private const float NeverSeenSeconds = 100000f;

        private readonly IPlayerHiding m_Hiding;
        private readonly IPlayerHidingControl m_HidingControl;
        private readonly INpcHearing m_Hearing;
        private bool m_IsCorrected;
        private bool m_IsTracked;
        private Vector3 m_LastKnown;
        private bool m_HasLastKnown;
        private float m_LastSeenTime = -NeverSeenSeconds;

        public ShadowSenses(IPlayerHiding hiding, IPlayerHidingControl hidingControl, INpcHearing hearing)
        {
            m_Hiding = hiding;
            m_HidingControl = hidingControl;
            m_Hearing = hearing;
        }

        /// <summary>Шкаф, в который игрок залез у бота на глазах; null - не видел.</summary>
        public IHidingLocker SeenLocker { get; private set; }

        /// <summary>Последнее, что бот узнал об игроке, - звук (идёт туда шагом поиска), а не вид.</summary>
        public bool IsLastHeard { get; private set; }

        public bool IsPlayerHidden => m_Hiding != null && m_Hiding.IsHidden.CurrentValue;

        public void Begin(NpcBlackboard blackboard)
        {
            m_IsCorrected = false;
            var locker = m_HidingControl?.Locker;

            if (locker == null && !IsPlayerHidden)
            {
                SeenLocker = null;
            }
            else if (blackboard.CanSeePlayer && !IsPlayerHidden && locker != null && SeenLocker != locker)
            {
                SeenLocker = locker;
                blackboard.Controller.LogDebug($"видел, как игрок лезет в шкаф {locker.Transform.name}");
            }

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
                IsLastHeard = false;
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

        /// <summary>Видит - погоня; услышал - идти на звук (место - в LastKnownPlayerPosition).</summary>
        public NpcStateId? React(NpcBlackboard blackboard)
        {
            if (blackboard.CanSeePlayer && blackboard.PlayerTransform != null)
            {
                return NpcStateId.Chase;
            }

            if (!TryHear(blackboard))
            {
                return null;
            }

            blackboard.Controller.LogDebug("услышал игрока - идёт на звук");
            return NpcStateId.GoToLastSeen;
        }

        /// <summary>Услышал шум игрока: место - в LastKnownPlayerPosition.</summary>
        public bool TryHear(NpcBlackboard blackboard)
        {
            if (m_Hearing == null || !m_Hearing.TryHear(out var place) || blackboard.CanSeePlayer || IsPlayerHidden)
            {
                return false;
            }

            blackboard.LastKnownPlayerPosition = place;
            blackboard.HasLastKnownPlayerPosition = true;
            IsLastHeard = true;
            return true;
        }

        public void ForgetLocker()
        {
            SeenLocker = null;
        }
    }
}
