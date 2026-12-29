using AZE.AdvancedFirstPerson;
using Game.Scripts.NPC.Runtime.Core;
using Game.Scripts.NPC.Runtime.Data;
using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.Flesh
{
    /// <summary>
    /// Зрение Flesh_3 поверх штатного (NpcPerception: конус, дальность, луч в голову или грудь игрока). Присевшего игрока бот
    /// видит только сбоку, не через верх укрытия: луч идёт горизонтально на высоте точки присевшего (Crouched Sight Point доля
    /// его роста от пола) от места бота под его глазами к этой точке. Упёрся в стол, стойку, стену - не видит, даже стоя
    /// вплотную к укрытию. Обошёл укрытие, и линия открыта, - видит. Кого не видит, того и не хватает (захват через укрытие
    /// требует «видит»). Стоящего - штатно (голова или грудь): стоящий за столом виден.
    /// Штатное зрение пишет ответ в NpcBlackboard до тика состояния. Состояния Flesh в начале тика поправляют его (Begin), а в
    /// конце возвращают штатное «видит» (End): иначе NpcPlayerTracker каждый кадр писал бы в журнал «видит игрока». Где бот
    /// видел игрока последним и как давно - по ответу Flesh. Потерял игрока на заносе - не видит его, пока не выровняется
    /// (FleshSkidBlindness).
    /// </summary>
    public sealed class FleshSight
    {
        // Присел: капсула игрока ниже этой доли его роста стоя.
        private const float CrouchedHeightShare = 0.75f;
        // Столько секунд назад бот видел игрока, если не видел ни разу.
        private const float NeverSeenSeconds = 100000f;
        private static readonly RaycastHit[] s_Hits = new RaycastHit[16];

        private readonly Transform m_Self;
        private readonly NpcTypeDefinitionSO m_Definition;
        private readonly float m_LowPointShare;
        private readonly FleshSkidBlindness m_Blindness;
        private Transform m_CachedPlayer;
        private CharacterController m_PlayerBody;
        private PlayerMovementStateMachine m_PlayerMovement;
        private float m_StandingHeight;
        private bool m_IsCorrected;
        private bool m_IsTracked;
        private Vector3 m_LastKnown;
        private bool m_HasLastKnown;
        private float m_LastSeenTime = -NeverSeenSeconds;

        /// <param name="lowPointShare">Низ корпуса присевшего - доля его роста от пола.</param>
        /// <param name="blindness">Слепота после заноса. Null - занос взгляд не сбивает.</param>
        public FleshSight(Transform self, NpcTypeDefinitionSO definition, float lowPointShare, FleshSkidBlindness blindness)
        {
            m_Self = self;
            m_Definition = definition;
            m_LowPointShare = lowPointShare;
            m_Blindness = blindness;
        }

        /// <summary>Штатное зрение видит игрока, но он присел за укрытием - Flesh его не видит (для отладки).</summary>
        public bool IsHidingCrouched { get; private set; }

        private int ObstacleMask => m_Definition.LineOfSightObstacles.value != 0
            ? m_Definition.LineOfSightObstacles.value
            : Physics.DefaultRaycastLayers;

        /// <summary>Начало тика состояния Flesh: в NpcBlackboard - что видит Flesh.</summary>
        public void Begin(NpcBlackboard blackboard)
        {
            m_IsCorrected = false;
            bool wasHiding = IsHidingCrouched;
            IsHidingCrouched = blackboard.CanSeePlayer && IsCrouchedBehindCover(blackboard.PlayerTransform);

            if (IsHidingCrouched != wasHiding)
            {
                blackboard.Controller.LogDebug(IsHidingCrouched
                    ? "игрок присел за укрытием - не видит его"
                    : "игрок больше не прячется присев");
            }

            bool isBlind = m_Blindness != null
                           && m_Blindness.Tick(blackboard, blackboard.CanSeePlayer && !IsHidingCrouched, Time.deltaTime);

            if (!IsHidingCrouched && !(isBlind && blackboard.CanSeePlayer))
            {
                return;
            }

            m_IsCorrected = true;
            blackboard.CanSeePlayer = false;
            blackboard.LastKnownPlayerPosition = m_LastKnown;
            blackboard.HasLastKnownPlayerPosition = m_IsTracked && m_HasLastKnown;
            blackboard.TimeSincePlayerLastSeen = Time.time - m_LastSeenTime;
        }

        /// <summary>Конец тика: запоминает, что знает Flesh (место могло поправить состояние), и возвращает штатное «видит».</summary>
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

        private bool IsCrouchedBehindCover(Transform player)
        {
            if (player == null)
            {
                return false;
            }

            if (m_CachedPlayer != player)
            {
                m_CachedPlayer = player;
                m_PlayerBody = player.GetComponent<CharacterController>();
                m_PlayerMovement = player.GetComponent<PlayerMovementStateMachine>();
                m_StandingHeight = 0f;
            }

            if (m_PlayerBody == null || !m_PlayerBody.enabled)
            {
                return false;
            }

            // Рост стоя - из настроек движения игрока; их нет - наибольший рост, какой был у его капсулы.
            float standing = m_PlayerMovement != null ? m_PlayerMovement.GetStandingHeight() : 0f;
            m_StandingHeight = standing > 0f ? standing : Mathf.Max(m_StandingHeight, m_PlayerBody.height);

            if (m_PlayerBody.height >= m_StandingHeight * CrouchedHeightShare)
            {
                return false;
            }

            // Только сбоку: от места бота под глазами, на высоте точки присевшего, горизонтально.
            var bounds = m_PlayerBody.bounds;
            var low = new Vector3(bounds.center.x, bounds.min.y + bounds.size.y * m_LowPointShare, bounds.center.z);
            var self = m_Self.position;
            return !IsVisible(new Vector3(self.x, low.y, self.z), low, player);
        }

        // Как у штатного зрения: свои коллайдеры бота не загораживают; луч сначала упёрся в игрока - виден.
        private bool IsVisible(Vector3 eye, Vector3 target, Transform player)
        {
            var toTarget = target - eye;
            float length = toTarget.magnitude;

            if (length < 0.01f)
            {
                return true;
            }

            int count = Physics.RaycastNonAlloc(eye, toTarget / length, s_Hits, length, ObstacleMask, QueryTriggerInteraction.Ignore);
            float nearestBlock = float.MaxValue;
            float playerHit = float.MaxValue;

            for (int i = 0; i < count; i++)
            {
                var hit = s_Hits[i].transform;

                if (hit.IsChildOf(m_Self))
                {
                    continue;
                }

                if (hit == player || hit.IsChildOf(player))
                {
                    playerHit = Mathf.Min(playerHit, s_Hits[i].distance);
                    continue;
                }

                nearestBlock = Mathf.Min(nearestBlock, s_Hits[i].distance);
            }

            return nearestBlock == float.MaxValue || playerHit < nearestBlock;
        }
    }
}
