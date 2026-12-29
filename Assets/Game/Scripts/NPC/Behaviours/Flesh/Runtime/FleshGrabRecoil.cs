using System;
using Game.Scripts.NPC.Runtime.Core;
using UnityEngine;
using UnityEngine.AI;

namespace Game.Scripts.NPC.Behaviours.Flesh
{
    /// <summary>
    /// Отход после захвата через низкое укрытие (клип LungeOver корень не двигает): с Recoil Time.x до Recoil Time.y секунды
    /// от начала захвата бот плавно отходит назад вместе с пойманным игроком, чтобы тело не вошло в стол. На сколько - по
    /// высоте укрытия между ними (верх коллайдеров под линией бот - игрок): Recoil Low Cover и Recoil High Cover, между ними -
    /// пропорционально. Место позади проверяется по NavMesh бота: меньше места - отходит, насколько может. Игрок к началу отхода
    /// не пойман - отхода нет. Высота укрытия, направление и длина отхода считаются в начале захвата: по ним же игрока поднимает
    /// над укрытием FleshGrabLift; пока он включён, отход тянет только бота.
    /// </summary>
    public sealed class FleshGrabRecoil
    {
        // Сколько точек на линии бот - игрок проверяется лучом сверху и какая часть линии у её концов не в счёт.
        private const int CoverSamples = 7;
        private const float CoverEdge = 0.2f;
        // Луч сверху начинается чуть ниже высоты, на которой бот тянется через укрытие.
        private const float CoverRayTop = 0.05f;
        // Столько оставить до края NavMesh позади.
        private const float EdgeMargin = 0.05f;
        private static readonly RaycastHit[] s_Hits = new RaycastHit[16];

        private readonly Transform m_Self;
        private readonly FleshHuntSettingsSO m_Settings;
        private NpcBlackboard m_Blackboard;
        private Func<bool> m_IsPlayerCarried;
        private Transform m_CachedPlayer;
        private CharacterController m_PlayerBody;
        private Vector3 m_Direction;
        private float m_Time;
        private float m_Distance;
        private float m_Moved;
        private bool m_IsActive;
        private bool m_IsStarted;

        public FleshGrabRecoil(Transform self, FleshHuntSettingsSO settings)
        {
            m_Self = self;
            m_Settings = settings;
        }

        /// <summary>Высота укрытия между ботом и игроком над полом бота, м (в начале захвата).</summary>
        public float CoverHeight { get; private set; }

        /// <summary>Куда бот отходит (по полу, от игрока).</summary>
        public Vector3 Direction => m_Direction;

        /// <summary>Где бот будет после отхода (длина - с проверкой по NavMesh).</summary>
        public Vector3 PlannedEnd { get; private set; }

        /// <summary>Отход начат и ещё не кончился (или ждёт своего времени).</summary>
        public bool IsActive => m_IsActive;

        /// <summary>Пока это true, игроком занят другой шаг (FleshGrabLift), и отход его не тянет.</summary>
        public void SetPlayerCarried(Func<bool> isPlayerCarried)
        {
            m_IsPlayerCarried = isPlayerCarried;
        }

        /// <summary>Начался захват через укрытие: отход начнётся через Recoil Time.x секунды.</summary>
        public void Begin(NpcBlackboard blackboard)
        {
            m_Blackboard = blackboard;
            m_Time = 0f;
            m_Moved = 0f;
            m_IsStarted = false;
            m_IsActive = true;
            Plan();
        }

        public void Tick(float deltaTime)
        {
            if (!m_IsActive)
            {
                return;
            }

            m_Time += deltaTime;
            float start = m_Settings.RecoilStart;
            float end = m_Settings.RecoilEnd;

            if (m_Time < start)
            {
                return;
            }

            if (!m_IsStarted && !TryStart())
            {
                m_IsActive = false;
                return;
            }

            float part = end > start ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start, end, m_Time)) : 1f;
            float target = m_Distance * part;
            var delta = m_Direction * (target - m_Moved);
            m_Moved = target;
            MoveSelf(delta);

            if (m_IsPlayerCarried == null || !m_IsPlayerCarried())
            {
                MovePlayer(delta);
            }

            if (m_Time >= end)
            {
                m_IsActive = false;
            }
        }

        // В начале захвата бот стоит: высота укрытия, направление и длина отхода.
        private void Plan()
        {
            var player = m_Blackboard.PlayerTransform;
            CoverHeight = 0f;
            m_Distance = 0f;
            m_Direction = -m_Self.forward;
            PlannedEnd = m_Self.position;

            if (player == null)
            {
                return;
            }

            var away = m_Self.position - player.position;
            away.y = 0f;
            m_Direction = away.sqrMagnitude > 0.0001f ? away.normalized : -m_Self.forward;
            CoverHeight = MeasureCover(player);
            float wanted = RecoilFor(CoverHeight);
            m_Distance = Room(wanted);
            PlannedEnd = m_Self.position + m_Direction * m_Distance;
            m_Blackboard.Controller.LogDebug($"захват через укрытие: укрытие {CoverHeight:F2} м - отход {wanted:F2} м, по NavMesh можно {m_Distance:F2} м");
        }

        private bool TryStart()
        {
            m_IsStarted = true;

            if (m_Blackboard.PlayerTransform == null || !m_Blackboard.Controller.IsPlayerCaptured)
            {
                m_Blackboard.Controller.LogDebug("захват через укрытие: игрок не пойман - без отхода");
                return false;
            }

            return m_Distance > 0f;
        }

        // Верх укрытия над полом бота: самый высокий коллайдер под линией бот - игрок (сами они и триггеры не в счёт).
        private float MeasureCover(Transform player)
        {
            var self = m_Self.position;
            var target = player.position;
            float top = self.y + m_Settings.ReachHeight - CoverRayTop;
            float height = 0f;

            for (int i = 0; i < CoverSamples; i++)
            {
                float t = Mathf.Lerp(CoverEdge, 1f - CoverEdge, i / (float)(CoverSamples - 1));
                var point = Vector3.Lerp(self, target, t);
                point.y = top;
                int count = Physics.RaycastNonAlloc(point, Vector3.down, s_Hits, m_Settings.ReachHeight, Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore);

                for (int h = 0; h < count; h++)
                {
                    var hit = s_Hits[h].transform;

                    if (hit.IsChildOf(m_Self) || hit == player || hit.IsChildOf(player) || player.IsChildOf(hit))
                    {
                        continue;
                    }

                    height = Mathf.Max(height, s_Hits[h].point.y - self.y);
                }
            }

            return height;
        }

        private float RecoilFor(float cover)
        {
            var low = m_Settings.RecoilLowCover;
            var high = m_Settings.RecoilHighCover;

            if (high.x <= low.x)
            {
                return cover >= high.x ? high.y : low.y;
            }

            return Mathf.Lerp(low.y, high.y, Mathf.InverseLerp(low.x, high.x, cover));
        }

        // Сколько места позади по NavMesh бота.
        private float Room(float wanted)
        {
            var agent = m_Blackboard.Agent;

            if (wanted <= 0f || agent == null || !agent.isActiveAndEnabled || !agent.isOnNavMesh)
            {
                return wanted;
            }

            var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };
            var from = agent.nextPosition;

            if (NavMesh.Raycast(from, from + m_Direction * wanted, out var hit, filter))
            {
                return Mathf.Max(0f, hit.distance - EdgeMargin);
            }

            return wanted;
        }

        private void MoveSelf(Vector3 delta)
        {
            var agent = m_Blackboard.Agent;

            if (agent != null && agent.isActiveAndEnabled && agent.isOnNavMesh)
            {
                agent.Move(delta);
                return;
            }

            m_Self.position += delta;
        }

        private void MovePlayer(Vector3 delta)
        {
            var player = m_Blackboard.PlayerTransform;

            if (player == null)
            {
                return;
            }

            if (m_CachedPlayer != player)
            {
                m_CachedPlayer = player;
                m_PlayerBody = player.GetComponentInParent<CharacterController>();
            }

            if (m_PlayerBody != null && m_PlayerBody.enabled)
            {
                m_PlayerBody.Move(delta);
                return;
            }

            var body = m_PlayerBody != null ? m_PlayerBody.transform : player;
            body.position += delta;
        }
    }
}
