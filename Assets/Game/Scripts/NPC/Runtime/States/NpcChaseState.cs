using Game.Scripts.InteractionObjects.Interfaces;
using Game.Scripts.NPC.Runtime.Core;
using UnityEngine;

namespace Game.Scripts.NPC.Runtime.States
{
    /// <summary>
    /// Погоня: агент через NavMesh бежит к игроку (к месту, где видел его последним).
    ///  - Игрок в досягаемости - атака (NpcStateId.Attack).
    ///  - Игрок пропал из виду (забежал за угол) - бот добегает до места, где видел его последним, и если игрока
    ///    там не видно - начинает поиск (NpcStateId.Search). Не добежал за LoseSightGiveUpDelay - тоже поиск.
    ///  - Сюжетная погоня (Blackboard.IsHunting: ForceHunt или ChaseStopsOnlyByStory) - бот всегда знает, где
    ///    игрок, не ищет и сам не останавливается: только по команде сюжета. Погоня, которая не сбрасывается
    ///    (Blackboard.IsRelentless, NpcController.SetRelentless), - та же сюжетная погоня, её не снимает и возврат
    ///    к спокойному поведению.
    ///  - Агрессию сняли извне (сюжет) - бросает погоню и возвращается к спокойному поведению.
    ///
    /// Двери на пути (NpcDoorNavigator - поиск двери по курсу движения): незапертую бот, если умеет,
    /// открывает на ходу (анимация открытия - человек или монстр, по облику). Запертую (или если
    /// открывать не умеет) - стоит и периодически дёргает ("DoorLockedTry"), а через LockedDoorGiveUpDelay
    /// переходит к поиску игрока по эту сторону двери. В сюжетной погоне от двери не отходит. В погоне, которая не
    /// сбрасывается (Blackboard.IsRelentless), - не отходит, пока путь к игроку идёт через неё: путь к игроку
    /// пересчитывается и у двери, до проверки двери, "впереди" - по свежему пути. Игрок оказался там, куда можно
    /// добежать не через запертую дверь (вышел за спину), - дверь уже не впереди, бот бежит к нему и нападает.
    /// Через запертую дверь бот не нападает.
    /// В погоне, которая не сбрасывается, запертая дверь замечается по пути с учётом тормозного пути (скорость и
    /// ускорение агента): бот тормозит заранее и встаёт центром в LockedDoorStopGap от полотна. Агент двигается до
    /// Update, и долгий кадр проносит его за черту - бот возвращается к черте в том же кадре, до отрисовки; дверь
    /// заперли у него перед носом (стоял ближе черты) - отходит шагом. Дверь впереди, пока центр бота по эту сторону её плоскости
    /// (сфера, начавшаяся внутри коллайдера двери, двери не теряет). Стучит, только когда встал; отсчёт стука не
    /// сбрасывается, когда дверь на кадр пропала, - только при входе в погоню.
    /// </summary>
    public class NpcChaseState : NpcState
    {
        private const float RepathInterval = 0.25f;
        private const float RepathTargetShift = 0.5f;
        private const float AttackVerticalTolerance = 1.5f;
        private const float LockedDoorStopGap = 0.85f;
        private const float LockedDoorLookAheadMargin = 0.3f;
        private const float LockedDoorArriveTolerance = 0.05f;
        private const float LockedDoorStandSpeed = 0.2f;
        private const float LockedDoorBackOffSpeed = 1.5f;

        private float m_RepathTimer;
        private Vector3 m_LastDestination;

        public override NpcStateId Id => NpcStateId.Chase;

        public override void Enter(NpcBlackboard blackboard)
        {
            if (blackboard.Definition.ChaseStopsOnlyByStory)
            {
                blackboard.IsHunting = true;
            }

            NpcNavigation.SetSpeed(blackboard.Agent, blackboard.Definition.ChaseSpeed);
            NpcNavigation.SetStopped(blackboard.Agent, false);

            if (blackboard.Agent != null)
            {
                blackboard.Agent.angularSpeed = Mathf.Max(blackboard.Agent.angularSpeed, 360f);
            }

            blackboard.DoorKnockTimer = 0f;
            blackboard.DoorBlockedTimer = 0f;
            // Отсчёт "потерял из виду" - с начала погони: иначе погоня по команде сюжета у бота, который давно
            // не видел игрока, сразу сменялась бы поиском.
            blackboard.TimeSincePlayerLastSeen = 0f;
            m_RepathTimer = 0f;

            if (blackboard.IsHunting || blackboard.CanSeePlayer || !blackboard.HasLastKnownPlayerPosition)
            {
                UpdatePlayerPosition(blackboard);
            }

            blackboard.Controller.PlayAnimationSound("Chase");
            blackboard.Controller.RaiseReachedChaseStart();
        }

        public override NpcStateId? Tick(NpcBlackboard blackboard, float deltaTime)
        {
            // Агрессию выключили извне (сюжет/граф) - бросаем погоню. Сюжетную погоню снимает только сюжет.
            if (!blackboard.IsHunting && !blackboard.IsAggressive)
            {
                blackboard.Controller.PrepareReturnToCalm();
                return blackboard.CalmState;
            }

            if (blackboard.IsHunting)
            {
                UpdatePlayerPosition(blackboard);
            }

            // Погоня, которая не сбрасывается: путь - до проверки двери, дверь ищется по ходу пути. Иначе бот, вставший у
            // запертой двери (или поставленный к ней графом - пути после переноса нет, "впереди" - куда он смотрит), не
            // перестраивал бы путь и считал бы дверь своей, даже когда игрок уже у него за спиной.
            if (blackboard.IsRelentless)
            {
                MoveTowards(blackboard, blackboard.LastKnownPlayerPosition, deltaTime);
            }

            var doorResult = HandleDoorsAhead(blackboard, deltaTime);

            if (doorResult.HasValue)
            {
                return doorResult.Value == NpcStateId.Chase ? null : doorResult;
            }

            bool knowsWherePlayerIs = blackboard.IsHunting || blackboard.CanSeePlayer;

            if (knowsWherePlayerIs && CanAttack(blackboard))
            {
                return NpcStateId.Attack;
            }

            if (!blackboard.IsRelentless)
            {
                MoveTowards(blackboard, blackboard.LastKnownPlayerPosition, deltaTime);
            }

            if (!knowsWherePlayerIs)
            {
                bool reachedLastSeen = NpcNavigation.HasArrived(blackboard.Agent, 0.6f);

                if (reachedLastSeen || blackboard.TimeSincePlayerLastSeen >= blackboard.Definition.LoseSightGiveUpDelay)
                {
                    blackboard.SearchCenter = blackboard.LastKnownPlayerPosition;
                    return NpcStateId.Search;
                }
            }

            return null;
        }

        public override void Exit(NpcBlackboard blackboard)
        {
            NpcNavigation.SetStopped(blackboard.Agent, false);
        }

        private static void UpdatePlayerPosition(NpcBlackboard blackboard)
        {
            if (blackboard.PlayerTransform == null)
            {
                return;
            }

            blackboard.LastKnownPlayerPosition = blackboard.PlayerTransform.position;
            blackboard.HasLastKnownPlayerPosition = true;
        }

        internal static bool CanAttack(NpcBlackboard blackboard)
        {
            // Игрока уже схватил другой бот - не нападаем.
            if (blackboard.AttackCooldownTimer > 0f || blackboard.PlayerTransform == null || blackboard.Controller.IsPlayerCaptured)
            {
                return false;
            }

            if (blackboard.DistanceToPlayer > blackboard.Definition.CatchDistance)
            {
                return false;
            }

            float verticalGap = Mathf.Abs(blackboard.PlayerTransform.position.y - blackboard.Controller.BodyPosition.y);

            if (verticalGap > AttackVerticalTolerance)
            {
                return false;
            }

            // Галочка "Хватать сразу" и любой бот посреди перелезания: нападает, только когда луч от груди бота до игрока
            // ничего не задевает.
            return !blackboard.Controller.GrabAtOnce && !blackboard.Controller.IsClimbing || blackboard.Controller.HasClearLineToPlayer();
        }

        private void MoveTowards(NpcBlackboard blackboard, Vector3 target, float deltaTime)
        {
            m_RepathTimer -= deltaTime;

            if (m_RepathTimer > 0f && (target - m_LastDestination).sqrMagnitude < RepathTargetShift * RepathTargetShift)
            {
                return;
            }

            m_RepathTimer = RepathInterval;
            m_LastDestination = target;
            NpcNavigation.TrySetDestination(blackboard.Agent, target);
        }

        /// <summary>
        /// null - двери нет или она уже не мешает; Chase - бот стоит перед дверью (остаться в погоне);
        /// Search - пора бросить дверь и искать игрока.
        /// </summary>
        private NpcStateId? HandleDoorsAhead(NpcBlackboard blackboard, float deltaTime)
        {
            if (blackboard.IsRelentless)
            {
                return HandleDoorsAheadRelentless(blackboard, deltaTime);
            }

            var door = NpcDoorNavigator.DetectDoorAhead(blackboard);

            if (door == null)
            {
                blackboard.DoorBlockedTimer = 0f;
                blackboard.DoorKnockTimer = 0f;
                NpcNavigation.SetStopped(blackboard.Agent, false);
                return null;
            }

            if (!door.IsLocked.CurrentValue && blackboard.Definition.CanOpenDoors)
            {
                // В погоне бот бежит - дверь распахивается с разбега, створкой от него.
                door.TryRushOpen(blackboard.Controller.GetDoorOpener(true), blackboard.Self.position);
                blackboard.DoorBlockedTimer = 0f;
                blackboard.DoorKnockTimer = 0f;
                NpcNavigation.SetStopped(blackboard.Agent, false);
                return null;
            }

            // Дверь не открыть - стоим, периодически дёргаем, а потом ищем игрока по эту сторону двери.
            NpcNavigation.SetStopped(blackboard.Agent, true);
            return StandAtLockedDoor(blackboard, door, deltaTime);
        }

        /// <summary>
        /// Погоня, которая не сбрасывается: незапертую дверь в шаге впереди бот распахивает с разбега, как обычно;
        /// запертую видит заранее - на тормозной путь вперёд по пути - и встаёт перед ней, не входя в неё.
        /// </summary>
        private NpcStateId? HandleDoorsAheadRelentless(NpcBlackboard blackboard, float deltaTime)
        {
            var definition = blackboard.Definition;
            var agent = blackboard.Agent;
            var nearDoor = NpcDoorNavigator.DetectDoorAhead(blackboard);

            if (nearDoor != null && !nearDoor.IsLocked.CurrentValue && definition.CanOpenDoors)
            {
                nearDoor.TryRushOpen(blackboard.Controller.GetDoorOpener(true), blackboard.Self.position);
            }

            if (!NpcNavigation.IsReady(agent))
            {
                return null;
            }

            Vector3 velocity = agent.velocity;
            velocity.y = 0f;
            float speed = velocity.magnitude;
            float acceleration = Mathf.Max(agent.acceleration, 0.1f);
            float braking = speed * speed / (2f * acceleration);
            float lookAhead = Mathf.Max(definition.DoorDetectionDistance,
                LockedDoorStopGap + braking + speed * deltaTime + LockedDoorLookAheadMargin);

            if (!NpcDoorNavigator.TryFindBlockingDoorOnPath(blackboard, lookAhead, LockedDoorStopGap,
                    out var door, out Vector3 faceNormal, out float toStop)
                || toStop > braking + speed * deltaTime + LockedDoorArriveTolerance)
            {
                // Запертой двери впереди нет или тормозить ещё рано. Отсчёт стука не сбрасывается: дверь могла
                // пропасть на кадр (путь пересчитывается), а бот так и стоит у неё.
                blackboard.DoorBlockedTimer = 0f;
                NpcNavigation.SetStopped(agent, false);
                return null;
            }

            NpcNavigation.SetStopped(agent, true);

            if (toStop > 0f)
            {
                // Не быстрее, чем можно, пройдя шаг этого кадра, ещё остановиться у черты.
                float allowed = acceleration * (Mathf.Sqrt(deltaTime * deltaTime + 2f * toStop / acceleration) - deltaTime);

                if (speed > allowed)
                {
                    agent.velocity = velocity * (allowed / speed);
                }
            }
            else
            {
                agent.velocity = Vector3.zero;

                if (toStop < -LockedDoorArriveTolerance)
                {
                    // Бот ближе черты: долгий кадр пронёс его с разбега - сразу обратно к черте; стоял ближе (дверь
                    // заперли у него перед носом) - отходит шагом. Руки и головы не в двери.
                    float backOff = speed > LockedDoorStandSpeed ? -toStop : Mathf.Min(-toStop, LockedDoorBackOffSpeed * deltaTime);
                    agent.Move(faceNormal * backOff);
                }
            }

            if (toStop > LockedDoorArriveTolerance && speed > LockedDoorStandSpeed)
            {
                // Ещё тормозит - стучать рано.
                return NpcStateId.Chase;
            }

            return StandAtLockedDoor(blackboard, door, deltaTime);
        }

        private static NpcStateId? StandAtLockedDoor(NpcBlackboard blackboard, IInteractionDoor door, float deltaTime)
        {
            blackboard.DoorBlockedTimer += deltaTime;
            blackboard.DoorKnockTimer -= deltaTime;

            if (blackboard.DoorKnockTimer <= 0f)
            {
                blackboard.DoorKnockTimer = blackboard.Definition.KnockInterval;

                if (blackboard.Definition.CanOpenDoors)
                {
                    door.TryOpenBy(blackboard.Controller.GetDoorOpener(true));
                }

                blackboard.Controller.PlayAnimationSound("DoorLockedTry");
            }

            if (!blackboard.IsHunting && blackboard.DoorBlockedTimer >= blackboard.Definition.LockedDoorGiveUpDelay)
            {
                // Дальше - поиск по эту сторону: дверь помечается непроходимой, точки поиска за ней не выбираются.
                Controllers.NpcDoorNavBlocker.Block(door);
                blackboard.DoorBlockedTimer = 0f;
                blackboard.DoorKnockTimer = 0f;
                NpcNavigation.SetStopped(blackboard.Agent, false);
                blackboard.ChaseReentrySuppressTimer = blackboard.Definition.WanderChaseSuppressDuration;
                blackboard.SearchCenter = blackboard.Self.position;
                return NpcStateId.Search;
            }

            return NpcStateId.Chase;
        }
    }
}
