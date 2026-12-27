using Game.Scripts.NPC.Runtime.States;
using UnityEngine;

namespace Game.Scripts.NPC.Runtime.Tentacles
{
    /// <summary>
    /// Снимок охоты (NpcShelfHuntState.GetTentacleSnapshot) -> вход живого режима решателя на этот кадр.
    /// Ничего не хранит и не выделяет: вызывается видом раз в кадр.
    /// Щупальца ведут тело (вес 1) - бег по линии, стояние, Pull, перелёт, поворот на месте (Rotate, Turn*);
    /// остальное (угол, свешивание, прыжок, убийство, промах, подъём) - клип (вес 0). Быстрая охота: ожидание на верху (Hang без клипа) - тоже щупальца.
    /// </summary>
    public static class SellerTentacleLive
    {
        /// <summary>Короткий сдвиг охоты перед перелётом (ShortShift = SampleStep * 0,5): перелёт начинается с этого места.</summary>
        public const float ShortShift = 0.5f;

        /// <summary>Длительность разворота Rotate у охоты (PivotSeconds).</summary>
        public const float PivotSeconds = 0.6f;

        /// <summary>Пороги поворота охоты (Face): до SkidDegrees доворачивается на ходу, до TurnMaxDegrees - клип TurnLeft/TurnRight, дальше Rotate.</summary>
        public const float SkidDegrees = 50f, TurnMaxDegrees = 135f;

        /// <summary>Сколько секунд охота будет поворачиваться перед следующим перелётом (0 - перелёт сразу или Pull).</summary>
        public static float LeapTurnSeconds(in NpcShelfHuntSnapshot snapshot)
        {
            if (!snapshot.HasNextLeap || snapshot.NextLeapToLane < 0 || snapshot.NextLeapFromLane < 0)
            {
                return 0f;
            }

            var net = snapshot.Network;
            var leap = net.Point(snapshot.NextLeapToLane, snapshot.NextLeapToS) - net.Point(snapshot.NextLeapFromLane, snapshot.NextLeapFromS);
            leap.y = 0f;

            if (leap.magnitude <= snapshot.StepMax)
            {
                return 0f;
            }

            // перелёт - вправо от бота (как StartStep охоты)
            float delta = Mathf.DeltaAngle(snapshot.Yaw, Mathf.Atan2(-leap.z, leap.x) * Mathf.Rad2Deg);

            if (Mathf.Abs(delta) <= SkidDegrees)
            {
                return 0f;
            }

            float clip = delta < 0f ? snapshot.TurnLeftSeconds : snapshot.TurnRightSeconds;
            return Mathf.Abs(delta) <= TurnMaxDegrees && clip > 0f ? clip : PivotSeconds;
        }

        /// <summary>Фаза, в которой тело ведут щупальца (вес 1).</summary>
        public static bool SolverPhase(in NpcShelfHuntSnapshot snapshot)
        {
            if (!snapshot.Active || snapshot.Network == null || snapshot.Lane < 0)
            {
                return false;
            }

            switch (snapshot.Phase)
            {
                case NpcShelfHuntSnapshot.HuntPhase.Run:
                case NpcShelfHuntSnapshot.HuntPhase.Rotate:
                    return true;
                case NpcShelfHuntSnapshot.HuntPhase.Hang:
                    // быстрая охота: ждёт на верху в стойке щупалец (свешивания нет)
                    return snapshot.Stance;
                case NpcShelfHuntSnapshot.HuntPhase.Clip:
                    return snapshot.Clip == NpcShelfHuntSnapshot.ClipKind.Pull
                           || snapshot.Clip == NpcShelfHuntSnapshot.ClipKind.AisleCross
                           || snapshot.Clip == NpcShelfHuntSnapshot.ClipKind.AisleCrossWide
                           || snapshot.Clip == NpcShelfHuntSnapshot.ClipKind.TurnLeft
                           || snapshot.Clip == NpcShelfHuntSnapshot.ClipKind.TurnRight;
                default:
                    return false;
            }
        }

        /// <summary>
        /// Клип, после которого она встаёт на линию (выход из угла, из виса): место известно с начала клипа (ClipEnd),
        /// решатель можно запустить там заранее, пока виден клип.
        /// </summary>
        public static bool PrepClip(in NpcShelfHuntSnapshot snapshot)
        {
            // в углу своей линии нет (Lane = -1), линия выхода - PendingLane
            return snapshot.Active && snapshot.Network != null && (snapshot.PendingLane >= 0 || snapshot.Lane >= 0)
                   && snapshot.Phase == NpcShelfHuntSnapshot.HuntPhase.Clip
                   && (snapshot.Clip == NpcShelfHuntSnapshot.ClipKind.CornerExit || snapshot.Clip == NpcShelfHuntSnapshot.ClipKind.HangOut);
        }

        /// <summary>Где она встанет после клипа: линия PendingLane (если задана, иначе Lane) и s - проекция ClipEnd на неё.</summary>
        public static void PrepPoint(in NpcShelfHuntSnapshot snapshot, out int lane, out float s)
        {
            var net = snapshot.Network;
            lane = snapshot.PendingLane >= 0 ? snapshot.PendingLane : snapshot.Lane;
            s = Vector3.Dot(snapshot.ClipEnd - net.Point(lane, 0f), net.Direction(lane));
        }

        /// <summary>Вход решателя для предзапуска: стойка в точке (lane, s), курс - конец клипа (ClipYaw + ClipTurn) или к перелёту отсюда.</summary>
        public static void MapStand(in NpcShelfHuntSnapshot snapshot, Bounds[] laneBox, int lane, float s, ref SellerTentacleSolver.LiveInput input)
        {
            var net = snapshot.Network;
            float yaw = snapshot.ClipYaw + snapshot.ClipTurn;
            input.Serial = snapshot.PhaseSerial;
            input.Kind = SellerTentacleSolver.LiveKind.Turn;
            input.Lane = lane;
            input.LaneStart = net.Point(lane, 0f);
            input.LaneDir = net.Direction(lane);
            input.LaneBox = laneBox[lane];
            input.S = s;
            input.RunTarget = s;
            input.RunSpeed = Mathf.Max(0.1f, snapshot.RunSpeed);
            input.BotYaw = yaw;
            input.TargetYaw = yaw;
            input.TurnLeft = 0f;
            input.HasNextLeap = snapshot.HasNextLeap && snapshot.NextLeapFromLane == lane && snapshot.NextLeapToLane >= 0;

            if (input.HasNextLeap)
            {
                input.NextLeapFromS = snapshot.NextLeapFromS;
                input.NextLeapTo = net.Point(snapshot.NextLeapToLane, snapshot.NextLeapToS);
                input.NextLeapBox = laneBox[snapshot.NextLeapToLane];
                var leap = input.NextLeapTo - net.Point(lane, s);
                leap.y = 0f;

                if (Mathf.Abs(snapshot.NextLeapFromS - s) <= ShortShift && leap.sqrMagnitude > 1e-6f)
                {
                    input.TargetYaw = Mathf.Atan2(leap.x, leap.z) * Mathf.Rad2Deg;
                }
            }
        }

        /// <summary>Вход решателя из снимка. laneBox - стеллаж под каждой линией (индекс линии охоты).</summary>
        public static void Map(in NpcShelfHuntSnapshot snapshot, Bounds[] laneBox, ref SellerTentacleSolver.LiveInput input)
        {
            var net = snapshot.Network;
            int lane = snapshot.Lane;
            input.Serial = snapshot.PhaseSerial;
            input.Lane = lane;
            input.LaneStart = net.Point(lane, 0f);
            input.LaneDir = net.Direction(lane);
            input.LaneBox = laneBox[lane];
            input.S = snapshot.S;
            input.RunTarget = snapshot.RunTarget;
            input.RunSpeed = Mathf.Max(0.1f, snapshot.RunSpeed);
            input.BotYaw = snapshot.ShownYaw;
            input.TurnLeft = 0f;
            input.LeapTurn = snapshot.Phase == NpcShelfHuntSnapshot.HuntPhase.Run ? LeapTurnSeconds(in snapshot) : 0f;

            // Во время перехода (клип самого перехода) следующий перелёт начинается с линии, куда она перелетает.
            // Охота пишет PendingLane ещё до поворота к перелёту (клип TurnLeft/TurnRight) - это ещё не переход.
            bool crossing = snapshot.Phase == NpcShelfHuntSnapshot.HuntPhase.Clip && snapshot.PendingLane >= 0
                            && (snapshot.Clip == NpcShelfHuntSnapshot.ClipKind.Pull
                                || snapshot.Clip == NpcShelfHuntSnapshot.ClipKind.AisleCross
                                || snapshot.Clip == NpcShelfHuntSnapshot.ClipKind.AisleCrossWide);
            int fromLane = crossing ? snapshot.PendingLane : lane;
            input.HasNextLeap = snapshot.HasNextLeap && snapshot.NextLeapFromLane == fromLane && snapshot.NextLeapToLane >= 0;
            bool leapHere = false;
            float leapYaw = 0f;

            if (input.HasNextLeap)
            {
                input.NextLeapFromS = snapshot.NextLeapFromS;
                input.NextLeapTo = net.Point(snapshot.NextLeapToLane, snapshot.NextLeapToS);
                input.NextLeapBox = laneBox[snapshot.NextLeapToLane];
                leapHere = !crossing && Mathf.Abs(snapshot.NextLeapFromS - snapshot.S) <= ShortShift;
                var leap = input.NextLeapTo - net.Point(lane, snapshot.S);
                leap.y = 0f;
                leapYaw = leap.sqrMagnitude > 1e-6f ? Mathf.Atan2(leap.x, leap.z) * Mathf.Rad2Deg : snapshot.ShownYaw;
            }

            input.TargetYaw = leapHere ? leapYaw : snapshot.ShownYaw;

            switch (snapshot.Phase)
            {
                case NpcShelfHuntSnapshot.HuntPhase.Hang:
                    // Быстрая охота, ожидание на верху: стояние лицом к игроку, перелёта отсюда нет (путь охоты в ожидании - только проверка).
                    input.Kind = SellerTentacleSolver.LiveKind.Turn;
                    input.RunTarget = input.S;
                    input.HasNextLeap = false;
                    input.LeapTurn = 0f;
                    input.TargetYaw = snapshot.ShownYaw;
                    return;
                case NpcShelfHuntSnapshot.HuntPhase.Rotate:
                    // Разворот на месте: для щупалец - стояние, тело доворачивается к перелёту (если он отсюда) или к цели охоты.
                    input.Kind = SellerTentacleSolver.LiveKind.Turn;
                    input.TargetYaw = leapHere ? leapYaw : snapshot.Yaw;
                    input.TurnLeft = Mathf.Max(0f, PivotSeconds - snapshot.Time);
                    return;
                case NpcShelfHuntSnapshot.HuntPhase.Clip:
                    break;
                default:
                    input.Kind = SellerTentacleSolver.LiveKind.Run;
                    return;
            }

            if (snapshot.Clip == NpcShelfHuntSnapshot.ClipKind.TurnLeft || snapshot.Clip == NpcShelfHuntSnapshot.ClipKind.TurnRight)
            {
                // Клип поворота: тоже стояние (его сдвиг корня в картинку не идёт - таз ставит вид).
                input.Kind = SellerTentacleSolver.LiveKind.Turn;
                input.TargetYaw = leapHere ? leapYaw : snapshot.ClipYaw + snapshot.ClipTurn;
                input.TurnLeft = Mathf.Max(0f, snapshot.ClipDuration - snapshot.Time);
                return;
            }

            // Pull и перелёт: тело от места, где оно сейчас, точно в ClipEnd за время клипа.
            input.Kind = SellerTentacleSolver.LiveKind.Cross;
            input.CrossFrom = snapshot.ClipStart + Quaternion.Euler(0f, snapshot.ClipYaw, 0f) * snapshot.ClipRootStart;
            input.CrossTo = snapshot.ClipEnd;
            input.CrossDuration = Mathf.Max(0.01f, snapshot.ClipDuration);
            input.CrossTime = snapshot.Time;
            int toLane = snapshot.PendingLane >= 0 ? snapshot.PendingLane : lane;
            input.CrossToLane = toLane;
            input.CrossToLaneStart = net.Point(toLane, 0f);
            input.CrossToLaneDir = net.Direction(toLane);
            input.CrossToBox = laneBox[toLane];
            input.CrossToS = snapshot.PendingLane >= 0 ? snapshot.PendingS : snapshot.S;
        }
    }
}
