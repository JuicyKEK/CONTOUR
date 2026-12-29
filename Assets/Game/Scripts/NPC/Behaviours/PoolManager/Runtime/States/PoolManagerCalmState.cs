using System.Collections.Generic;
using System;
using Game.Scripts.NPC.Runtime.Core;
using Game.Scripts.NPC.Runtime.States;
using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.PoolManager
{
    /// <summary>
    /// Спокойное состояние PoolManager (Patrol), всё, что не погоня и не поиск игрока:
    ///  - в воде - PoolManagerSwim (плавает, плывёт на звук, бьёт из воды, хватает игрока в воде, вылезает);
    ///  - на суше - по решению PoolManagerLandBrain: к радио, по точкам суши, в погоню (Chase), на звук (GoToLastSeen); бродил
    ///    и впервые услышал игрока - сначала замирает и прислушивается (Listen, не чаще Listen Cooldown), потом идёт на звук;
    ///  - заперт в сауне - бьёт в дверь (стоит на Sauna Door Point); печь включена - бьёт Door Bang Seconds, высыхает и падает
    ///    (Dry_Collapse), тело остаётся;
    ///  - мёртв - ничего.
    /// Ходит по суше штатным шагом бота (двери открывает, у запертых стучит).
    /// </summary>
    public sealed class PoolManagerCalmState : NpcState
    {
        private enum LandStep
        {
            None,
            Walk,
            Pause,
            Stand,
            Bang,
            Collapse,
            Listen
        }

        // Штатный шаг бота к точке, без голоса на старте.
        private sealed class Walk : NpcMoveToState
        {
            protected override string GetStartSoundKey(NpcBlackboard blackboard) => null;
        }

        private const float FaceDegreesPerSecond = 240f;
        // Ближе этого к Sauna Door Point запертая дверь сауны его не останавливает (м).
        private const float DoorApproachDistance = 1.5f;

        private readonly PoolManagerMind m_Mind;
        private readonly Action m_OnDied;
        private readonly Walk m_Walk = new();
        private readonly List<Vector3> m_WalkWay = new();
        private NpcPace m_WalkPace;
        private bool m_IsWalkExact;
        private LandStep m_Step;
        private PoolManagerLandIntent m_Intent = PoolManagerLandIntent.Roam;
        private bool m_IsWalking;
        private Vector3 m_WalkTarget;
        private float m_StepTime;
        private float m_PauseSeconds;
        private Transform m_RoamPoint;
        private bool m_SwimStarted;
        private Vector3 m_ListenPlace;

        /// <param name="onDied">Высох и упал: бот выключается, тело остаётся.</param>
        public PoolManagerCalmState(PoolManagerMind mind, Action onDied)
        {
            m_Mind = mind;
            m_OnDied = onDied;
        }

        public override NpcStateId Id => NpcStateId.Patrol;

        /// <summary>Что делает сейчас (для отладки).</summary>
        public string StepName => m_Mind.Phase == PoolManagerPhase.Water ? "вода: " + m_Mind.Swim.Current : $"суша: {m_Intent} / {m_Step}";

        public override void Enter(NpcBlackboard blackboard)
        {
            m_Step = LandStep.None;
            m_IsWalking = false;

            if (m_Mind.Phase == PoolManagerPhase.Water)
            {
                m_Mind.Body.SetAgent(false, blackboard.Self.position);

                if (!m_SwimStarted)
                {
                    m_SwimStarted = true;
                    m_Mind.Swim.Begin();
                }
            }
            else if (m_Mind.Phase == PoolManagerPhase.Land)
            {
                m_Mind.Body.Locomotion();
            }
        }

        public override NpcStateId? Tick(NpcBlackboard blackboard, float deltaTime)
        {
            switch (m_Mind.Phase)
            {
                case PoolManagerPhase.Water:
                    return TickWater(blackboard, deltaTime);
                case PoolManagerPhase.Land:
                    m_Mind.Senses.Begin(blackboard);
                    var next = TickLand(blackboard, deltaTime);
                    m_Mind.Senses.End(blackboard);
                    return next;
                default:
                    return null;
            }
        }

        public override void Exit(NpcBlackboard blackboard)
        {
            StopWalk(blackboard);

            if (m_Step == LandStep.Bang || m_Step == LandStep.Listen)
            {
                m_Mind.Body.Locomotion();
            }

            m_Step = LandStep.None;
        }

        private NpcStateId? TickWater(NpcBlackboard blackboard, float deltaTime)
        {
            m_Mind.Swim.Tick(deltaTime);

            if (!m_Mind.Swim.IsDone)
            {
                return null;
            }

            // Вылез: на сушу, агент - на борту.
            m_Mind.Phase = PoolManagerPhase.Land;
            m_Mind.Body.SetAgent(true, blackboard.Self.position);
            m_Mind.Body.Locomotion();
            blackboard.Controller.LogDebug("на суше");
            m_Step = LandStep.None;
            return null;
        }

        private NpcStateId? TickLand(NpcBlackboard blackboard, float deltaTime)
        {
            m_StepTime += deltaTime;

            if (m_Step == LandStep.Collapse)
            {
                TickCollapse(blackboard);
                return null;
            }

            var senses = m_Mind.Senses;
            var player = blackboard.PlayerTransform;
            bool heard = senses.TryHearPlayer(out var place);

            if (heard)
            {
                m_Mind.MarkHeard();
            }

            if (m_Step == LandStep.Listen)
            {
                return TickListen(blackboard, heard, place, deltaTime);
            }

            var lure = senses.ActiveLure(blackboard.Self.position);
            var situation = new PoolManagerLandSituation
            {
                SeesPlayer = senses.SeesNear(player),
                HeardPlayer = heard,
                HeardRecently = m_Mind.HeardRecently,
                LureSounding = lure != null,
                LureInSauna = lure != null && PoolManagerBox.Contains(m_Mind.SaunaArea, lure.Position),
                InSauna = m_Mind.IsInSauna,
                Bolted = m_Mind.Story.IsBolted,
                StoveOn = m_Mind.Story.IsStoveOn
            };

            var intent = PoolManagerLandBrain.Decide(situation);

            if (intent != PoolManagerLandIntent.Dry)
            {
                m_Mind.DryTime = 0f;
            }

            if (intent != m_Intent)
            {
                blackboard.Controller.LogDebug($"суша: {m_Intent} -> {intent}");
                var previous = m_Intent;
                m_Intent = intent;
                LeaveStep(blackboard);

                // Бродил и впервые услышал игрока (не видит его) - сначала прислушивается.
                if (intent == PoolManagerLandIntent.GoToSound && previous == PoolManagerLandIntent.Roam && m_Mind.CanListen)
                {
                    StartListen(blackboard, place);
                    return null;
                }
            }

            switch (intent)
            {
                case PoolManagerLandIntent.Chase:
                    PoolManagerSenses.Remember(blackboard, player.position);
                    return NpcStateId.Chase;

                case PoolManagerLandIntent.GoToSound:
                    PoolManagerSenses.Remember(blackboard, place);
                    return NpcStateId.GoToLastSeen;

                case PoolManagerLandIntent.Lure:
                    TickStandAt(blackboard, lure.Position, m_Mind.Settings.LureStopDistance, deltaTime);
                    return null;

                case PoolManagerLandIntent.Bang:
                case PoolManagerLandIntent.Dry:
                    TickBang(blackboard, intent == PoolManagerLandIntent.Dry, deltaTime);
                    return null;

                case PoolManagerLandIntent.Wait:
                    if (lure != null && situation.LureInSauna)
                    {
                        TickStandAt(blackboard, lure.Position, m_Mind.Settings.LureStopDistance, deltaTime);
                    }
                    else
                    {
                        StopWalk(blackboard);
                        m_Step = LandStep.Stand;
                    }

                    return null;

                default:
                    TickRoam(blackboard, player, deltaTime);
                    return null;
            }
        }

        // Замер и прислушивается (Listen); услышал снова - запоминает новое место; увидел игрока - погоня; клип кончился - на звук.
        private void StartListen(NpcBlackboard blackboard, Vector3 place)
        {
            StopWalk(blackboard);
            m_Mind.MarkListened();
            m_ListenPlace = place;
            m_Step = LandStep.Listen;
            m_StepTime = 0f;
            m_Mind.Body.Play(PoolManagerBody.ListenState, true);
            blackboard.Controller.LogDebug("услышал - прислушивается");
        }

        private NpcStateId? TickListen(NpcBlackboard blackboard, bool heard, Vector3 place, float deltaTime)
        {
            // Пока слушал, его заперли - решает заново (заперт).
            if (m_Mind.IsTrapped)
            {
                LeaveStep(blackboard);
                return null;
            }

            if (heard)
            {
                m_ListenPlace = place;
            }

            var player = blackboard.PlayerTransform;

            if (m_Mind.Senses.SeesNear(player))
            {
                LeaveStep(blackboard);
                m_Intent = PoolManagerLandIntent.Chase;
                PoolManagerSenses.Remember(blackboard, player.position);
                return NpcStateId.Chase;
            }

            if (m_StepTime < PoolManagerBody.Length(m_Mind.Settings.Listen, 0f))
            {
                return null;
            }

            LeaveStep(blackboard);
            m_Intent = PoolManagerLandIntent.GoToSound;
            PoolManagerSenses.Remember(blackboard, m_ListenPlace);
            return NpcStateId.GoToLastSeen;
        }

        // К точке и стоять у неё (радио).
        private void TickStandAt(NpcBlackboard blackboard, Vector3 point, float stopDistance, float deltaTime)
        {
            var offset = point - blackboard.Self.position;
            offset.y = 0f;

            if (offset.magnitude <= stopDistance + 0.3f && m_Step != LandStep.Walk || m_Step == LandStep.Stand)
            {
                if (m_Step != LandStep.Stand)
                {
                    StopWalk(blackboard);
                    m_Step = LandStep.Stand;
                }

                NpcNavigation.FaceTowards(blackboard.Self, point, FaceDegreesPerSecond, deltaTime);
                return;
            }

            if (m_Step != LandStep.Walk || (m_WalkTarget - point).sqrMagnitude > 0.25f)
            {
                var target = offset.magnitude > stopDistance ? point - offset.normalized * stopDistance : blackboard.Self.position;
                target = m_Mind.AwayFromDoors(target, blackboard.Definition.DoorDetectionMask);
                StartWalk(blackboard, target, NpcPace.Calm);
                m_WalkTarget = point;
            }

            if (TickWalk(blackboard, deltaTime))
            {
                StopWalk(blackboard);
                m_Step = LandStep.Stand;
            }
        }

        // Ходит между точками суши; игрок в пустой чаше - не останавливается у выходов из неё.
        private void TickRoam(NpcBlackboard blackboard, Transform player, float deltaTime)
        {
            // Засов закрыли, пока он шёл к точке в сауне, - туда уже не идёт (не встаёт у запертой двери).
            if (m_Step == LandStep.Walk && m_RoamPoint != null && m_Mind.IsBehindBolt(m_RoamPoint.position))
            {
                StopWalk(blackboard);
                m_Step = LandStep.None;
            }

            if (m_Step == LandStep.Walk)
            {
                if (TickWalk(blackboard, deltaTime))
                {
                    StopWalk(blackboard);
                    m_Step = LandStep.Pause;
                    m_StepTime = 0f;
                    m_PauseSeconds = UnityEngine.Random.Range(m_Mind.Settings.RoamPauseMin, m_Mind.Settings.RoamPauseMax);
                }

                return;
            }

            bool playerInBowl = m_Mind.IsPlayerInBowl(player);

            if (m_Step == LandStep.Pause && m_StepTime < m_PauseSeconds && !(playerInBowl && m_Mind.IsNearExit(blackboard.Self.position)))
            {
                return;
            }

            var next = m_Mind.PickRoamPoint(m_RoamPoint, playerInBowl);

            if (next == null)
            {
                m_Step = LandStep.Pause;
                m_StepTime = 0f;
                m_PauseSeconds = m_Mind.Settings.RoamPauseMax;
                return;
            }

            m_RoamPoint = next;
            StartWalk(blackboard, next.position, NpcPace.Calm);
            blackboard.Controller.LogDebug($"идёт к точке '{next.name}'");
        }

        // Заперт: идёт к двери изнутри и бьёт в неё; печь включена - бьёт Door Bang Seconds и падает.
        private void TickBang(NpcBlackboard blackboard, bool isDrying, float deltaTime)
        {
            var settings = m_Mind.Settings;
            var door = m_Mind.SaunaDoorPoint;

            if (isDrying)
            {
                m_Mind.DryTime += deltaTime;
            }

            if (m_Step != LandStep.Bang)
            {
                var target = door != null ? door.position : blackboard.Self.position;
                var offset = target - blackboard.Self.position;
                offset.y = 0f;

                if (offset.magnitude > 0.35f)
                {
                    if (m_Step != LandStep.Walk)
                    {
                        StartWalk(blackboard, target, NpcPace.Search, true);
                    }

                    if (!TickWalk(blackboard, deltaTime))
                    {
                        // Общий шаг "идти в точку" встаёт перед запертой дверью за полметра до места удара. Здесь дверь и есть цель:
                        // последний метр он идёт дальше, иначе не бьёт в неё и не высыхает.
                        if (offset.magnitude < DoorApproachDistance)
                        {
                            NpcNavigation.SetStopped(blackboard.Agent, false);
                        }

                        return;
                    }
                }

                StopWalk(blackboard);
                m_Step = LandStep.Bang;
                m_StepTime = 0f;
                m_Mind.Body.Play(PoolManagerBody.DoorBangState, true, settings.DoorBangFade);
                blackboard.Controller.LogDebug(isDrying ? "заперт, печь включена - бьёт в дверь и сохнет" : "заперт - бьёт в дверь");
            }

            if (door != null)
            {
                blackboard.Self.rotation = Quaternion.RotateTowards(blackboard.Self.rotation,
                    Quaternion.Euler(0f, door.eulerAngles.y, 0f), FaceDegreesPerSecond * deltaTime);
            }

            if (isDrying && m_Mind.DryTime >= settings.DoorBangSeconds)
            {
                m_Step = LandStep.Collapse;
                m_StepTime = 0f;

                // Падает там, где тело ляжет свободно (не в полку, печь, дверь); агент мёртвому не нужен.
                var place = m_Mind.FindCorpsePlace(blackboard.PlayerTransform, out bool isFree);
                m_Mind.Body.SetAgent(false, blackboard.Self.position);
                blackboard.Self.position = place;
                m_Mind.Body.Play(PoolManagerBody.DryCollapseState, true);
                blackboard.Controller.LogDebug(isFree ? "высыхает и падает" : "высыхает и падает, но свободного места для тела нет");
            }
        }

        private void TickCollapse(NpcBlackboard blackboard)
        {
            // Засов открыли посреди падения - падение не отменить, он уже высох.
            if (m_StepTime < PoolManagerBody.Length(m_Mind.Settings.DryCollapse, 2f))
            {
                return;
            }

            m_Mind.Phase = PoolManagerPhase.Dead;
            m_Mind.Story.MarkDried();
            m_Mind.Body.BecomeBody();
            blackboard.Controller.LogDebug("высох, тело лежит");
            m_OnDied?.Invoke();
        }

        private void LeaveStep(NpcBlackboard blackboard)
        {
            StopWalk(blackboard);

            if (m_Step == LandStep.Bang || m_Step == LandStep.Listen)
            {
                m_Mind.Body.Locomotion();
            }

            m_Step = LandStep.None;
            m_StepTime = 0f;
        }

        // Идёт к точке; через дверь сауны - по оси проёма (точки перед и за полотном, точно).
        private void StartWalk(NpcBlackboard blackboard, Vector3 target, NpcPace pace, bool exact = false)
        {
            StopWalk(blackboard);
            m_Mind.Body.Locomotion();
            m_WalkWay.Clear();
            m_Mind.AddSaunaDoorWay(blackboard.Self.position, target, m_WalkWay);
            m_WalkWay.Add(target);
            m_WalkPace = pace;
            m_IsWalkExact = exact;
            EnterWalkPoint(blackboard);
            m_IsWalking = true;
            m_Step = LandStep.Walk;
        }

        private void EnterWalkPoint(NpcBlackboard blackboard)
        {
            blackboard.MoveTarget = m_WalkWay[0];
            blackboard.MoveTargetRotation = null;
            blackboard.MovePace = m_WalkPace;
            blackboard.MoveTargetKey = null;
            blackboard.IsMoveExact = m_WalkWay.Count > 1 || m_IsWalkExact;
            m_Walk.Enter(blackboard);
        }

        // true - дошёл до последней точки.
        private bool TickWalk(NpcBlackboard blackboard, float deltaTime)
        {
            if (!m_IsWalking || m_Walk.Tick(blackboard, deltaTime) != NpcStateId.Idle)
            {
                return false;
            }

            if (m_WalkWay.Count <= 1)
            {
                return true;
            }

            m_Walk.Exit(blackboard);
            m_WalkWay.RemoveAt(0);
            EnterWalkPoint(blackboard);
            return false;
        }

        private void StopWalk(NpcBlackboard blackboard)
        {
            if (!m_IsWalking)
            {
                return;
            }

            m_IsWalking = false;
            m_Walk.Exit(blackboard);
            NpcNavigation.Halt(blackboard.Agent);
        }
    }
}
