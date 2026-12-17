using Game.Scripts.NPC.Runtime.Core;
using Game.Scripts.NPC.Runtime.States;
using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.Fearful
{
    /// <summary>
    /// Бегство пугливого монстра (подменяет стандартную панику): бежит быстрее игрока (Flee Speed), не пробегая мимо
    /// игрока (ближе Pass Radius) и не упираясь в запертые двери. Раз в RecalcInterval решает заново, куда:
    ///  1. угол, из-за которого можно выглядывать, дальше от игрока, чем он сейчас (RefugeCornerPicker); добежал и игрок
    ///     его не преследует - выглядывает оттуда (Peek), преследует - бежит дальше;
    ///  2. угла нет - место дальше от игрока (EscapePointFinder): в петлях он так уходит по кругу;
    ///  3. бежать некуда (все выходы ближе к игроку или мимо него) и он видит игрока - садится и трясётся (Cower); не видит -
    ///     стоит лицом к игроку и ждёт.
    /// Игрок не преследует его Relocate Seconds - крадётся к самому дальнему углу, откуда игрока видно (Sneak).
    /// </summary>
    public class FearfulFleeState : NpcPanicState
    {
        private const float RecalcInterval = 0.5f;
        // Ближе этого к цели, м, - цель надо выбрать новую (если игрок всё ещё преследует).
        private const float NearTargetDistance = 1f;

        private readonly FearfulContext m_Context;
        private readonly RefugeCornerPicker m_RefugePicker;
        private readonly EscapePointFinder m_EscapeFinder;
        private float m_RecalcTimer;
        private bool m_HasTarget;
        private Vector3 m_Target;
        private INpcCorner m_TargetCorner;

        public FearfulFleeState(FearfulContext context)
        {
            m_Context = context;
            m_RefugePicker = new RefugeCornerPicker(context.Settings.EscapeMargin);
            m_EscapeFinder = new EscapePointFinder(context.Settings.EscapeMargin);
        }

        public override void Enter(NpcBlackboard blackboard)
        {
            base.Enter(blackboard);
            NpcNavigation.SetSpeed(blackboard.Agent, m_Context.Settings.FleeSpeed);
            m_RecalcTimer = 0f;
            m_HasTarget = false;
            m_TargetCorner = null;
        }

        public override NpcStateId? Tick(NpcBlackboard blackboard, float deltaTime)
        {
            if (m_Context.IsTorn)
            {
                return null;
            }

            if (m_HasTarget && FearfulMoves.HandleDoorAhead(blackboard, true))
            {
                m_RecalcTimer = 0f;
            }

            if (IsAtTarget(blackboard))
            {
                if (m_TargetCorner != null && !m_Context.Senses.IsChased)
                {
                    m_Context.CurrentCorner = m_TargetCorner;
                    return NpcStateId.Peek;
                }

                m_RecalcTimer = 0f;
            }

            m_RecalcTimer -= deltaTime;

            if (m_RecalcTimer <= 0f)
            {
                m_RecalcTimer = RecalcInterval;
                RecalculateFleeDestination(blackboard);
            }

            // Бежит.
            if (m_HasTarget && !IsAtTarget(blackboard))
            {
                return null;
            }

            // Бежать некуда, и он видит игрока - садится и трясётся.
            if (!m_HasTarget && m_Context.Senses.CanSeePlayer)
            {
                return NpcStateId.Cower;
            }

            // Добежал или бежать некуда, а игрока не видно: стоит лицом к игроку и ждёт.
            FearfulMoves.FacePlayer(blackboard, deltaTime);
            return m_Context.TryPickRelocation(blackboard) ? NpcStateId.Sneak : null;
        }

        private bool IsAtTarget(NpcBlackboard blackboard)
        {
            return m_HasTarget && !blackboard.Agent.pathPending && FearfulMoves.HasArrived(blackboard);
        }

        protected override void RecalculateFleeDestination(NpcBlackboard blackboard)
        {
            var query = m_Context.CreateQuery(blackboard, m_TargetCorner);

            // Игрок не преследует - бежит, куда бежал (там выглядывает или ждёт).
            if (m_HasTarget && !m_Context.Senses.IsChased)
            {
                return;
            }

            if (m_HasTarget && m_TargetCorner == null && !IsNearTarget(blackboard) && EscapePointFinder.IsStillGood(query, m_Target))
            {
                return;
            }

            var corner = m_RefugePicker.Pick(query);

            if (corner != null && CornerPaths.TryGetApproach(blackboard.Agent, corner, out var approach)
                               && !(corner == m_TargetCorner && IsNearTarget(blackboard)))
            {
                SetTarget(blackboard, approach, corner);
                return;
            }

            if (m_EscapeFinder.TryFind(query, out var point))
            {
                SetTarget(blackboard, point, null);
                return;
            }

            if (m_HasTarget)
            {
                blackboard.Controller.LogDebug("бежать некуда - все выходы ближе к игроку или мимо него");
            }

            m_HasTarget = false;
            m_TargetCorner = null;
            NpcNavigation.Halt(blackboard.Agent);
        }

        private void SetTarget(NpcBlackboard blackboard, Vector3 point, INpcCorner corner)
        {
            bool isSame = m_HasTarget && corner == m_TargetCorner && (point - m_Target).sqrMagnitude < 0.01f;
            m_Target = point;
            m_TargetCorner = corner;
            m_HasTarget = NpcNavigation.TrySetDestination(blackboard.Agent, point);
            NpcNavigation.SetSpeed(blackboard.Agent, m_Context.Settings.FleeSpeed);

            if (m_HasTarget && !isSame)
            {
                blackboard.Controller.LogDebug(corner != null ? "бежит к углу" : "бежит от игрока");
            }
        }

        private bool IsNearTarget(NpcBlackboard blackboard)
        {
            var offset = m_Target - blackboard.Self.position;
            offset.y = 0f;
            return offset.magnitude <= NearTargetDistance;
        }
    }
}
