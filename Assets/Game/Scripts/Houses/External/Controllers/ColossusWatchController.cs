using System.Collections.Generic;
using Game.Scripts.Contracts;
using Game.Scripts.Houses.Runtime.Data;
using Game.Scripts.Houses.Runtime.Interfaces;
using Game.Scripts.Houses.Zones;
using JuicyDI;
using JuicyDI.Attributes;
using UnityEngine;

namespace Game.Scripts.Houses.Controllers
{
    /// <summary>
    /// Колосс следит за игроком и решает, когда ударить: игрок слишком долго на одном уступе, задел триггер, велел сюжет
    /// (<see cref="IColossusStriker"/>). Триггер и сюжет ждут, если рука занята. Пока рука поднимается, она идёт за игроком
    /// вдоль стены; спрятался - бьёт туда, где видела его последним.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(143)]
    [DisallowMultipleComponent]
    public class ColossusWatchController : MonoBehaviour, IColossusStriker, ISequence, IUpdateSequence
    {
        [SerializeField] private ColossusHandSettingsSO m_Settings;
        [Tooltip("Объект, под которым лежат триггеры удара.")]
        [SerializeField] private Transform m_TriggersRoot;

        [Inject] private IHousesPlayerPlace m_Place;
        [Inject] private IColossusHand m_Hand;
        [Inject(IsOptional = true)] private IPlayerCapture m_PlayerCapture;

        private readonly Queue<ColossusTarget> m_Requests = new();
        private ColossusStrikeTrigger[] m_Triggers;
        private IColossusLedge m_Ledge;
        private float m_RestTime;
        private bool m_IsFollowing;

        /// <summary>Сколько секунд игрок уже на этом уступе (для проверок).</summary>
        public float LedgeTime { get; private set; }

        public void MethodInit()
        {
            m_Triggers = m_TriggersRoot.GetComponentsInChildren<ColossusStrikeTrigger>(true);
        }

        public void MethodStart()
        {
        }

        public void RequestStrike(ColossusTarget target)
        {
            m_Requests.Enqueue(target);
        }

        public void CustomUpdate()
        {
            if (!m_Place.IsInArea || (m_PlayerCapture != null && m_PlayerCapture.IsCaptured))
            {
                ForgetLedge();
                return;
            }

            WatchLedge();
            CheckTriggers();

            if (!m_Hand.IsFree)
            {
                m_RestTime = m_Settings.RestBetweenSeconds;
                Follow();
            }
            else if (m_Requests.TryDequeue(out var request))
            {
                Strike(request, false);
            }
            else
            {
                CountLedge();
            }
        }

        private void WatchLedge()
        {
            if (m_Place.IsSheltered)
            {
                ForgetLedge();
            }
            else if (m_Place.Ledge != null && m_Place.Ledge != m_Ledge)
            {
                // Подпрыгнул над тем же уступом - время идёт дальше, перебрался на другой - сначала.
                m_Ledge = m_Place.Ledge;
                LedgeTime = 0f;
            }
        }

        private void CheckTriggers()
        {
            foreach (var trigger in m_Triggers)
            {
                if (trigger == null || trigger.IsFired || !trigger.isActiveAndEnabled || !trigger.Contains(m_Place.Feet))
                {
                    continue;
                }

                if (trigger.Point != null)
                {
                    trigger.MarkFired();
                    m_Requests.Enqueue(trigger.Point.Target);
                }
                else if (m_Ledge != null && m_Hand.IsFree)
                {
                    trigger.MarkFired();
                    Strike(BringIntoView(GetLedgeTarget()), true);
                }
            }
        }

        private void CountLedge()
        {
            m_RestTime -= Time.deltaTime;

            if (m_Ledge == null || m_RestTime > 0f)
            {
                return;
            }

            LedgeTime += Time.deltaTime;

            if (LedgeTime >= (m_Ledge.IsFirst ? m_Settings.FirstLedgeSeconds : m_Settings.LedgeSeconds))
            {
                Strike(BringIntoView(GetLedgeTarget()), true);
            }
        }

        private void Follow()
        {
            if (m_IsFollowing && m_Ledge != null)
            {
                m_Hand.Aim(GetLedgeTarget());
            }
        }

        private void Strike(ColossusTarget target, bool isFollowing)
        {
            if (m_Hand.TryStrike(target))
            {
                m_IsFollowing = isFollowing;
                LedgeTime = 0f;
            }
        }

        private ColossusTarget GetLedgeTarget()
        {
            return m_Ledge.GetTarget(m_Place.Feet, m_Settings.AimHeight);
        }

        // Сторона выбирается один раз, в начале удара: дальше рука идёт за игроком, но угла не меняет (ColossusHandController.Aim).
        private ColossusTarget BringIntoView(ColossusTarget target)
        {
            if (m_Ledge.IsArmAngleFixed)
            {
                return target;
            }

            var look = Vector3.ProjectOnPlane(m_Place.Player.CameraTransform.forward, Vector3.up).normalized;
            var right = Vector3.Cross(Vector3.up, -target.Outward);
            float side = Vector3.Dot(look, right);

            if (m_Settings.LookArmAngle <= 0f || Mathf.Abs(side) < Mathf.Sin(m_Settings.LookSideDegrees * Mathf.Deg2Rad))
            {
                return target;
            }

            float armAngle = side > 0f ? -m_Settings.LookArmAngle : m_Settings.LookArmAngle;
            return new ColossusTarget(target.Point, target.Outward, armAngle, target.Strength, target.IsAlongWall);
        }

        private void ForgetLedge()
        {
            m_Ledge = null;
            LedgeTime = 0f;
        }
    }
}
