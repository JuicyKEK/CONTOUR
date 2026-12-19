using System;
using System.Collections.Generic;
using Game.Scripts.NPC.Runtime.Controllers;
using Game.Scripts.NPC.Runtime.Core;
using Game.Scripts.NPC.Runtime.Data;
using Game.Scripts.NPC.Runtime.Interfaces;
using UnityEngine;

namespace Game.Scripts.NPC.Runtime.States
{
    /// <summary>
    /// Охота поверху - по верху стеллажей (анимации - INpcShelfHuntAnimations профиля, линии верха - NpcShelfLane):
    ///  1. Бот висит в углу под потолком (Corner Loop). Пока не дана команда Watch, просто висит; после неё - Corner Seconds
    ///     секунд или пока игрок на него не посмотрит (Player Looks), но не меньше Corner Min Seconds.
    ///  2. Выходит из угла на верх стеллажа (Corner Exit) и бежит к игроку по верху (Run): самый быстрый путь по линиям
    ///     и перелётам через проходы (NpcShelfNetwork), путь пересчитывается каждые Replan Seconds. Перелёт - вправо от
    ///     бота, поэтому перед ним бот поворачивается: до 50° - на бегу, до 135° - поворотом на краю (Turn Left/Right),
    ///     больше - разворотом на месте (Pull). Короткий шаг на соседнюю линию (до Step Max) - подтягиванием.
    ///  3. Игрок внизу ближе Kill Reach к линии - бот встаёт так, чтобы игрок был там, где в первом кадре анимации
    ///     убийства, и убивает его не вставая (NpcController.KillInReach: игрока подтягивает к нему). Игрок дальше от
    ///     всех линий - бот ждёт на ближайшей к нему точке, свесившись в проход (Hang), пока игрок не подойдёт.
    /// Бот на охоте вне NavMesh: агент выключен, бота ведёт это состояние. Масштаб модели на охоте - Hunt Scale профиля.
    /// </summary>
    public sealed class NpcShelfHuntState : NpcState
    {
        /// <summary>Настройки охоты (заполняет поведение бота).</summary>
        public sealed class Settings
        {
            public Animator Animator;
            public Transform Model;
            public IReadOnlyList<NpcShelfLane> Lanes;
            public Transform Corner;
            public INpcPlayerCheck PlayerLooks;
            public float CornerSeconds = 10f;
            public float CornerMinSeconds = 1f;
            public float KillReach = 2.2f;
            public float KillSnap = 0.6f;
            public float MinLeap = 0.5f;
            public float MaxLeap = 4.5f;
            public float StepMax = 1.2f;
            public float EndMargin = 0.3f;
            public float ReplanSeconds = 0.5f;

            /// <summary>Убийство начинается (имя его анимации): показать манекен игрока.</summary>
            public Action<string> KillStarting;
        }

        private enum Phase
        {
            Corner,
            Clip,
            Run,
            Rotate,
            Hang,
            Killed
        }

        private enum After
        {
            Step,
            Land,
            Replan,
            Hang,
            Goal
        }

        private enum GoalKind
        {
            Kill,
            Hang
        }

        private struct GoalInfo
        {
            public GoalKind Kind;
            public float Sign;
        }

        // Поворот до стольких градусов - на бегу, до TurnMaxDegrees - поворотом на краю, больше - разворотом на месте.
        private const float SkidDegrees = 50f;
        private const float TurnMaxDegrees = 135f;
        private const float TurnSpeed = 360f;
        private const float PivotSeconds = 0.6f;
        private const float FadeSeconds = 0.15f;
        private const float ExitFadeSeconds = 0.3f;
        private const float SampleStep = 1f;
        // Сдвиг по линии до стольких метров перед перелётом - без разворота (половина шага точек перелётов).
        private const float ShortShift = SampleStep * 0.5f;
        // Цели "ждать, свесившись" хуже любой цели "убить": к ним бот идёт, только если убить негде.
        private const float HangPenalty = 1000f;
        // Игрок должен быть внизу: ниже верха хотя бы на столько (м).
        private const float MinDrop = 1f;
        // Насколько (м) место убийства может уйти за конец линии - дальше эта линия для убийства не годится.
        private const float KillClampTolerance = 1f;
        // Ждёт, свесившись, пока лучшая цель - на этой же линии ближе этого (м) и с той же стороны.
        private const float HangKeepDistance = 1f;
        private const int MaxChain = 8;

        private readonly Settings m_Settings;
        private readonly List<NpcShelfNetwork.Goal> m_Goals = new();
        private readonly List<GoalInfo> m_GoalInfos = new();
        private readonly List<NpcShelfNetwork.Step> m_Path = new();

        private NpcBlackboard m_Blackboard;
        private INpcShelfHuntAnimations m_Animations;
        private NpcShelfNetwork m_Network;
        private Phase m_Phase;
        private After m_After;
        private float m_Time;
        private bool m_IsWatching;
        private int m_Chain;

        private int m_Lane = -1;
        private float m_S;
        private Vector3 m_Position;
        private float m_Yaw;
        private float m_ShownYaw;

        private int m_StepIndex;
        private float m_RunTarget;
        private float m_ReplanTimer;

        private bool m_HasGoal;
        private NpcShelfNetwork.Goal m_Goal;
        private GoalInfo m_GoalInfo;
        private bool m_HasKill;
        private NpcKillClip m_Kill;
        private Vector2 m_PlayerAt;

        private NpcShelfMoveClip m_Clip;
        private Vector3 m_ClipStart;
        private Vector3 m_ClipCarry;
        private float m_ClipYaw;
        private Vector3 m_ClipEnd;
        private float m_RotateFrom;
        private int m_PendingLane = -1;
        private float m_PendingS;
        private string m_PlayingState;

        public NpcShelfHuntState(Settings settings)
        {
            m_Settings = settings ?? new Settings();
        }

        public override NpcStateId Id => NpcStateId.ShelfHunt;

        /// <summary>Бот на охоте висит в углу.</summary>
        public bool IsInCorner => m_Phase == Phase.Corner;

        /// <summary>Бот бежит к игроку или ждёт его (вышел из угла).</summary>
        public bool HasLeftCorner => m_Phase != Phase.Corner;

        /// <summary>Отсчёт в углу начался (Watch).</summary>
        public bool IsWatching => m_IsWatching;

        /// <summary>Линия верха, на которой бот сейчас (-1 - в углу).</summary>
        public int Lane => m_Lane;

        /// <summary>Начать отсчёт в углу: Corner Seconds или пока игрок не посмотрит.</summary>
        public void Watch()
        {
            if (!m_IsWatching)
            {
                m_IsWatching = true;
                m_Time = 0f;
            }
        }

        public override void Enter(NpcBlackboard blackboard)
        {
            m_Blackboard = blackboard;
            m_Animations = blackboard.Definition != null ? blackboard.Definition.AnimationProfile as INpcShelfHuntAnimations : null;

            if (m_Animations == null)
            {
                Debug.LogWarning($"[NPC] '{blackboard.Self.name}': в профиле анимаций нет охоты поверху (INpcShelfHuntAnimations) - " +
                                 "бот стоит на месте.", blackboard.Self);
            }

            // Бот вне NavMesh: агент выключен, позу на точке контроллер вернёт на место бота, а не к агенту.
            if (blackboard.Agent != null)
            {
                NpcNavigation.Halt(blackboard.Agent);
                blackboard.Agent.enabled = false;
            }

            m_Network ??= new NpcShelfNetwork(m_Settings.Lanes, m_Settings.EndMargin, m_Settings.MinLeap, m_Settings.MaxLeap, SampleStep);

            if (m_Settings.Model != null && m_Animations != null)
            {
                m_Settings.Model.localScale = Vector3.one * m_Animations.HuntScale;
            }

            m_HasKill = m_Animations != null && m_Animations.TryChooseShelfKill(out m_Kill, out m_PlayerAt);
            m_IsWatching = false;
            m_Lane = -1;
            m_HasGoal = false;
            m_Path.Clear();
            m_PlayingState = null;

            var corner = m_Settings.Corner;
            m_Position = corner != null ? corner.position : blackboard.Self.position;
            m_Yaw = corner != null ? corner.eulerAngles.y : blackboard.Self.eulerAngles.y;
            m_ShownYaw = m_Yaw;
            Apply();

            if (m_Animations != null)
            {
                PlayNow(m_Animations.CornerLoop);
            }

            SetPhase(Phase.Corner);
            blackboard.Controller.LogDebug($"охота поверху: в углу; линий {m_Network.LaneCount}, перелётов {m_Network.LeapCount}" +
                                           (m_HasKill ? $", убийство '{m_Kill.AnimatorState}'" : ", убийства нет"));
        }

        public override void Exit(NpcBlackboard blackboard)
        {
            m_IsWatching = false;
        }

        public override NpcStateId? Tick(NpcBlackboard blackboard, float deltaTime)
        {
            if (m_Animations == null || m_Phase == Phase.Killed)
            {
                return null;
            }

            m_Chain = 0;
            m_Time += deltaTime;

            switch (m_Phase)
            {
                case Phase.Corner:
                    TickCorner();
                    break;
                case Phase.Clip:
                    TickClip();
                    break;
                case Phase.Run:
                    TickRun(deltaTime);
                    break;
                case Phase.Rotate:
                    TickRotate();
                    break;
                case Phase.Hang:
                    TickHang(deltaTime);
                    break;
            }

            if (m_Phase != Phase.Rotate && m_Phase != Phase.Killed)
            {
                m_ShownYaw = Mathf.MoveTowardsAngle(m_ShownYaw, m_Yaw, TurnSpeed * deltaTime);
            }

            if (m_Phase != Phase.Killed)
            {
                Apply();
            }

            return null;
        }

        // ---------------------------------------------------------------- угол

        private void TickCorner()
        {
            if (!m_IsWatching || m_Blackboard.PlayerTransform == null)
            {
                m_Time = 0f;
                return;
            }

            bool isSeen = m_Time >= m_Settings.CornerMinSeconds && m_Settings.PlayerLooks != null && m_Settings.PlayerLooks.IsMet;

            if (m_Time < m_Settings.CornerSeconds && !isSeen)
            {
                return;
            }

            m_Blackboard.Controller.LogDebug(isSeen ? $"игрок посмотрел через {m_Time:F2} с - выходит из угла"
                : $"{m_Time:F2} с в углу - выходит");

            var exit = m_Animations.CornerExit;
            var end = m_Position + Quaternion.Euler(0f, m_Yaw, 0f) * exit.RootMove;

            // Выходит на ближайшую линию верха.
            if (m_Network.TryFindNearest(end, out int lane, out float s))
            {
                m_PendingLane = lane;
                m_PendingS = s;
                end = m_Network.Point(lane, s);
            }

            // Выход - со смешиванием из петли (петля могла дойти до любого кадра).
            BeginClip(exit, m_Yaw, m_Position, end, After.Land, ExitFadeSeconds);
        }

        // ---------------------------------------------------------------- клипы со сдвигом

        /// <summary>
        /// Клип со сдвигом: бот (объект) стоит в start (повёрнут на yaw), корень скелета идёт по клипу, а остаток до end
        /// бот проходит сам за время клипа. В конце бот в end, повёрнут на yaw + Turn клипа.
        /// </summary>
        private void BeginClip(NpcShelfMoveClip clip, float yaw, Vector3 rootStart, Vector3 end, After after,
            float fadeSeconds = FadeSeconds)
        {
            var rotation = Quaternion.Euler(0f, yaw, 0f);
            m_Clip = clip;
            m_ClipYaw = yaw;
            m_ClipStart = rootStart - rotation * clip.RootStart;
            m_ClipEnd = end;
            m_ClipCarry = end - (m_ClipStart + rotation * clip.RootMove);
            m_Yaw = yaw;
            m_Position = m_ClipStart;
            m_After = after;

            // Клип со сдвигом всегда с начала: тот же клип ещё играет - сразу с кадра 0.
            if (m_PlayingState == clip.AnimatorState)
            {
                PlayNow(clip);
            }
            else
            {
                CrossFade(clip, fadeSeconds);
            }

            SetPhase(Phase.Clip);
        }

        private void TickClip()
        {
            float duration = Mathf.Max(0.01f, m_Clip.Duration);
            float t = Mathf.Clamp01(m_Time / duration);
            m_Position = m_ClipStart + m_ClipCarry * Mathf.SmoothStep(0f, 1f, t);

            if (t < 1f)
            {
                return;
            }

            // Конец клипа: бот там, где корень, следующий клип - с кадра 0 (поза его конца - начало бега).
            m_Position = m_ClipEnd;
            m_Yaw = Mathf.Repeat(m_ClipYaw + m_Clip.Turn, 360f);
            m_ShownYaw = m_Yaw;
            Continue(m_After);
        }

        private void Continue(After after)
        {
            if (++m_Chain > MaxChain)
            {
                // Защита от зацикливания: дальше - в следующем кадре.
                EnterRunIdle();
                return;
            }

            switch (after)
            {
                case After.Land:
                    if (m_PendingLane >= 0)
                    {
                        m_Lane = m_PendingLane;
                        m_S = m_PendingS;
                        m_PendingLane = -1;
                    }

                    m_Position = m_Network.Point(m_Lane, m_S);
                    PlayNow(m_Animations.Run);
                    Replan();
                    break;
                case After.Replan:
                    PlayNow(m_Animations.Run);
                    Replan();
                    break;
                case After.Hang:
                    CrossFade(m_Animations.HangLoop, 0.05f);
                    SetPhase(Phase.Hang);
                    m_ReplanTimer = m_Settings.ReplanSeconds;
                    break;
                case After.Goal:
                    ArriveAtGoal();
                    break;
                default:
                    StartStep();
                    break;
            }
        }

        // ---------------------------------------------------------------- путь

        private void Replan()
        {
            m_ReplanTimer = m_Settings.ReplanSeconds;

            if (m_Lane < 0 || !BuildGoals())
            {
                EnterRunIdle();
                return;
            }

            if (!m_Network.TryPlan(m_Lane, m_S, m_Goals, Mathf.Max(0.1f, m_Animations.Run.Speed), LeapSeconds, m_Path, out int goal))
            {
                EnterRunIdle();
                return;
            }

            m_HasGoal = true;
            m_Goal = m_Goals[goal];
            m_GoalInfo = m_GoalInfos[goal];
            m_StepIndex = 0;
            StartStep();
        }

        private bool BuildGoals()
        {
            m_Goals.Clear();
            m_GoalInfos.Clear();
            var player = m_Blackboard.PlayerTransform;

            if (player == null)
            {
                return false;
            }

            var position = player.position;

            for (int lane = 0; lane < m_Network.LaneCount; lane++)
            {
                float distance = m_Network.Distance(lane, position, out float s);
                var point = m_Network.Point(lane, s);
                var direction = m_Network.Direction(lane);
                var right = new Vector3(direction.z, 0f, -direction.x);
                var offset = position - point;
                offset.y = 0f;
                float sign = Vector3.Dot(offset, right) >= 0f ? 1f : -1f;
                bool isBelow = position.y < point.y - MinDrop;

                if (m_HasKill && isBelow && distance <= m_Settings.KillReach)
                {
                    float along = m_Network.Along(lane, position) - sign * m_PlayerAt.y;
                    float killS = m_Network.Clamp(lane, along);

                    if (Mathf.Abs(killS - along) <= KillClampTolerance)
                    {
                        m_Goals.Add(new NpcShelfNetwork.Goal { Lane = lane, S = killS, ExtraCost = 0f });
                        m_GoalInfos.Add(new GoalInfo { Kind = GoalKind.Kill, Sign = sign });
                    }
                }

                m_Goals.Add(new NpcShelfNetwork.Goal { Lane = lane, S = s, ExtraCost = HangPenalty + distance * 3f });
                m_GoalInfos.Add(new GoalInfo { Kind = GoalKind.Hang, Sign = sign });
            }

            return m_Goals.Count > 0;
        }

        private float LeapSeconds(float distance)
        {
            if (distance <= m_Settings.StepMax)
            {
                return distance / Mathf.Max(0.1f, m_Animations.Pull.Speed);
            }

            return LeapClip(distance).Duration;
        }

        private NpcShelfMoveClip LeapClip(float distance)
        {
            var cross = m_Animations.AisleCross;
            var wide = m_Animations.AisleCrossWide;

            if (!wide.IsSet)
            {
                return cross;
            }

            if (!cross.IsSet)
            {
                return wide;
            }

            float crossError = Mathf.Abs(distance - (cross.RootMove - cross.RootStart).magnitude);
            float wideError = Mathf.Abs(distance - (wide.RootMove - wide.RootStart).magnitude);
            return crossError <= wideError ? cross : wide;
        }

        private void StartStep()
        {
            if (++m_Chain > MaxChain)
            {
                EnterRunIdle();
                return;
            }

            if (m_StepIndex >= m_Path.Count)
            {
                ArriveAtGoal();
                return;
            }

            var step = m_Path[m_StepIndex];

            if (step.Kind == NpcShelfNetwork.StepKind.Run)
            {
                float delta = step.S - m_S;

                // Короткий сдвиг перед перелётом - не разворачиваясь: перелёт начнётся с этого места (разницу добирает
                // его смещение), без разворота ради нескольких сантиметров.
                if (Mathf.Abs(delta) < 0.05f || (Mathf.Abs(delta) <= ShortShift && m_StepIndex + 1 < m_Path.Count))
                {
                    m_StepIndex++;
                    StartStep();
                    return;
                }

                if (!Face(YawOf(m_Network.Direction(m_Lane) * Mathf.Sign(delta)), After.Step))
                {
                    return;
                }

                m_RunTarget = step.S;
                EnterRun();
                return;
            }

            var from = m_Network.Point(m_Lane, m_S);
            var to = m_Network.Point(step.ToLane, step.ToS);
            var leap = to - from;
            leap.y = 0f;
            m_PendingLane = step.ToLane;
            m_PendingS = step.ToS;

            // Короткий шаг на соседнюю линию - подтягиванием, куда бы бот ни смотрел.
            if (leap.magnitude <= m_Settings.StepMax || !LeapClip(leap.magnitude).IsSet)
            {
                m_StepIndex++;
                BeginClip(m_Animations.Pull, m_Yaw, from, to, After.Land);
                return;
            }

            // Перелёт - вправо от бота: сначала повернуться так, чтобы другая линия была справа.
            float yaw = YawOf(new Vector3(-leap.z, 0f, leap.x));

            if (!Face(yaw, After.Step))
            {
                return;
            }

            m_StepIndex++;
            var clip = LeapClip(leap.magnitude);
            m_Blackboard.Controller.LogDebug($"перелёт {leap.magnitude:F2} м '{clip.AnimatorState}' на линию {step.ToLane}");
            BeginClip(clip, yaw, from, to, After.Land);
        }

        private void ArriveAtGoal()
        {
            if (!m_HasGoal)
            {
                EnterRunIdle();
                return;
            }

            float yaw = YawOf(m_Network.Direction(m_Goal.Lane) * m_GoalInfo.Sign);

            if (m_GoalInfo.Kind == GoalKind.Hang)
            {
                if (!Face(yaw, After.Goal))
                {
                    return;
                }

                m_Blackboard.Controller.LogDebug($"игрок не достать - свесилась на линии {m_Lane}");
                BeginClip(m_Animations.HangIn, yaw, m_Position, m_Position, After.Hang);
                return;
            }

            if (!Face(yaw, After.Goal))
            {
                return;
            }

            Kill(yaw);
        }

        private void Kill(float yaw)
        {
            m_S = m_Goal.S;
            m_Lane = m_Goal.Lane;
            m_Position = m_Network.Point(m_Lane, m_S);
            m_Yaw = yaw;
            m_ShownYaw = yaw;
            Apply();
            SetPhase(Phase.Killed);
            m_Blackboard.Controller.LogDebug($"убивает с верха: '{m_Kill.AnimatorState}', линия {m_Lane}");
            m_Settings.KillStarting?.Invoke(m_Kill.AnimatorState);
            m_Blackboard.Controller.KillInReach();
        }

        // ---------------------------------------------------------------- бег и повороты

        /// <summary>
        /// Повернуться к yaw. True - уже смотрит туда (до SkidDegrees - доворачивается на ходу); false - начат поворот,
        /// после него - after.
        /// </summary>
        private bool Face(float yaw, After after)
        {
            float delta = Mathf.DeltaAngle(m_Yaw, yaw);

            if (Mathf.Abs(delta) <= SkidDegrees)
            {
                m_Yaw = yaw;
                return true;
            }

            var turn = delta < 0f ? m_Animations.TurnLeft : m_Animations.TurnRight;

            if (Mathf.Abs(delta) <= TurnMaxDegrees && turn.IsSet)
            {
                // Поворот на краю: бот остаётся на линии в той же точке.
                BeginClip(turn, m_Yaw, m_Position, m_Position, after);
                return false;
            }

            m_RotateFrom = m_ShownYaw;
            m_Yaw = yaw;
            m_After = after;
            CrossFade(m_Animations.Pull);
            SetPhase(Phase.Rotate);
            return false;
        }

        private void TickRotate()
        {
            float t = Mathf.Clamp01(m_Time / PivotSeconds);
            m_ShownYaw = Mathf.LerpAngle(m_RotateFrom, m_Yaw, Mathf.SmoothStep(0f, 1f, t));

            if (t >= 1f)
            {
                m_ShownYaw = m_Yaw;
                Continue(m_After);
            }
        }

        private void EnterRun()
        {
            if (m_Phase != Phase.Run)
            {
                CrossFade(m_Animations.Run);
                SetPhase(Phase.Run);
            }
        }

        /// <summary>Идти некуда (или защита от зацикливания): бег на месте до следующего пересчёта.</summary>
        private void EnterRunIdle()
        {
            m_RunTarget = m_S;
            m_HasGoal = false;
            m_Path.Clear();
            EnterRun();
        }

        private void TickRun(float deltaTime)
        {
            if (m_Lane >= 0)
            {
                m_S = Mathf.MoveTowards(m_S, m_RunTarget, Mathf.Max(0.1f, m_Animations.Run.Speed) * deltaTime);
                m_Position = m_Network.Point(m_Lane, m_S);
            }

            if (m_HasGoal && m_GoalInfo.Kind == GoalKind.Kill && m_Lane == m_Goal.Lane
                && Mathf.Abs(m_S - m_Goal.S) <= m_Settings.KillSnap)
            {
                ArriveAtGoal();
                return;
            }

            m_ReplanTimer -= deltaTime;

            if (m_ReplanTimer <= 0f)
            {
                Replan();
                return;
            }

            if (m_Path.Count > 0 && Mathf.Abs(m_S - m_RunTarget) < 0.001f)
            {
                m_StepIndex++;
                StartStep();
            }
        }

        // ---------------------------------------------------------------- ждёт, свесившись

        private void TickHang(float deltaTime)
        {
            m_ReplanTimer -= deltaTime;

            if (m_ReplanTimer > 0f)
            {
                return;
            }

            m_ReplanTimer = m_Settings.ReplanSeconds;
            int lane = m_Lane;
            float s = m_S;
            float sign = m_GoalInfo.Sign;

            if (!BuildGoals() || !m_Network.TryPlan(m_Lane, m_S, m_Goals, Mathf.Max(0.1f, m_Animations.Run.Speed), LeapSeconds,
                    m_Path, out int goal))
            {
                return;
            }

            var best = m_Goals[goal];
            var info = m_GoalInfos[goal];
            bool isHere = best.Lane == lane && Mathf.Abs(best.S - s) <= HangKeepDistance && Mathf.Approximately(info.Sign, sign);

            if (isHere && info.Kind == GoalKind.Hang)
            {
                return;
            }

            m_HasGoal = true;
            m_Goal = best;
            m_GoalInfo = info;

            // Игрок подошёл к тому месту, где она свесилась, - убивает сразу (из позы свесившись).
            if (isHere && info.Kind == GoalKind.Kill && Mathf.Abs(best.S - s) <= m_Settings.KillSnap)
            {
                Kill(m_Yaw);
                return;
            }

            BeginClip(m_Animations.HangOut, m_Yaw, m_Position, m_Position, After.Replan);
        }

        // ---------------------------------------------------------------- общее

        private void SetPhase(Phase phase)
        {
            m_Phase = phase;
            m_Time = 0f;
        }

        private void Apply()
        {
            m_Blackboard.Self.SetPositionAndRotation(m_Position, Quaternion.Euler(0f, m_ShownYaw, 0f));
        }

        private void CrossFade(NpcShelfMoveClip clip, float fade = FadeSeconds)
        {
            var animator = m_Settings.Animator;

            if (animator == null || !clip.IsSet || !animator.isActiveAndEnabled)
            {
                return;
            }

            if (m_PlayingState == clip.AnimatorState)
            {
                return;
            }

            m_PlayingState = clip.AnimatorState;
            animator.CrossFadeInFixedTime(clip.AnimatorState, fade, 0, 0f);
        }

        private void PlayNow(NpcShelfMoveClip clip)
        {
            var animator = m_Settings.Animator;

            if (animator == null || !clip.IsSet || !animator.isActiveAndEnabled)
            {
                return;
            }

            m_PlayingState = clip.AnimatorState;
            animator.Play(clip.AnimatorState, 0, 0f);
        }

        private static float YawOf(Vector3 direction)
        {
            direction.y = 0f;
            return direction.sqrMagnitude > 0.000001f ? Quaternion.LookRotation(direction).eulerAngles.y : 0f;
        }
    }
}
