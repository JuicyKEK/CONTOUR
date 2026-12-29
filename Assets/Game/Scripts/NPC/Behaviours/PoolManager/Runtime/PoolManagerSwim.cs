using System;
using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.PoolManager
{
    /// <summary>
    /// PoolManager в воде (схема владельца: «В воде быстрый: стоять у края долго нельзя, длинная рука хватает с двух метров»).
    /// Плывёт сам, без навигационной сетки, внутри чаши (PoolManagerBowl); агент выключен. Корень - на высоте борта, пока вода
    /// полная (в клипах вода на −0,35 от корня), ниже вода - ниже и корень, но не ниже дна.
    ///  1. Спокойно плавает между случайными точками, на каждой держится на воде (Drift Pause).
    ///  2. Услышал шаги, бег игрока или шум (вентиль, радио) - быстро плывёт к стенке точно напротив звука и там слушает
    ///     (Edge Watch Seconds). Тихо стоящего у края ближе Reach Edge Distance дольше Edge Linger Seconds тоже «слышит».
    ///  3. Игрок услышан, он в досягаемости руки, а управляющий у стенки точно напротив него - удар из воды (Swim_Reach): знак -
    ///     подъём из воды (0,2-0,95 с), пока он доворачивается за игроком; дальше ось удара не меняется. В секунду удара игрок в
    ///     полосе руки (Strike Half Width + Player Radius от оси, не дальше руки) - убийство из воды (Kill_FromWater через
    ///     NpcController.KillInReach), отошёл - промах, снова плавает.
    ///  4. Игрок в воде глубже Deep Player Depth (спустился по ступеням, прыгнул с борта): плывёт к нему на Deep Player Swim Speed
    ///     без слуха и без знака и хватает (Kill_PoolManager: корень на дне, но лицо над водой). Вышел мельче до хватки - не хватает.
    ///  5. Вода слита (сюжет): идёт по дну (или плывёт, где ещё глубоко) к стенке под Climb Out Point и вылезает: Climb_Out для
    ///     дна 2,2 м, Climb_Out_Low для 1,4 м (по глубине у стенки), дальше - суша.
    /// Пока игрока нельзя заметить (шкаф, без управления, схвачен), он его не слышит и не трогает.
    /// </summary>
    public sealed class PoolManagerSwim
    {
        public enum Step
        {
            Drift,
            Pause,
            ToSound,
            Watch,
            Strike,
            DeepGrab,
            ToClimb,
            Climb,
            Done
        }

        private const float ArriveDistance = 0.15f;
        // Слышал игрока не раньше стольких секунд назад - доплыв, бьёт, если он в досягаемости.
        private const float HeardMemorySeconds = 2.5f;
        // Бросок к игроку в воде: хватает, когда до него столько сверх Deep Kill Distance.
        private const float DeepGrabSlack = 0.25f;

        private readonly PoolManagerSettingsSO m_Settings;
        private readonly PoolManagerBowl m_Bowl;
        private readonly PoolManagerBody m_Body;
        private readonly PoolManagerSenses m_Senses;
        private readonly PoolManagerStory m_Story;
        private readonly Transform m_Self;
        private readonly Func<Transform> m_Player;
        private readonly Action<bool> m_Kill;
        private readonly Action<string> m_Log;
        private Step m_Step = Step.Drift;
        private float m_StepTime;
        private float m_Speed;
        private Vector3 m_Target;
        private float m_PauseSeconds;
        private float m_HeardAt = -100f;
        private Vector3 m_HeardPlace;
        private float m_LingerTime;
        private bool m_HasStruck;
        private Vector3 m_StrikeAxis;
        private float m_ClimbSeconds;

        /// <param name="kill">Убить игрока из воды (NpcController.KillInReach); true - игрок сам в воде (Kill_PoolManager), false -
        /// с борта (Kill_FromWater).</param>
        public PoolManagerSwim(PoolManagerSettingsSO settings, PoolManagerBowl bowl, PoolManagerBody body, PoolManagerSenses senses,
            PoolManagerStory story, Transform self, Func<Transform> player, Action<bool> kill, Action<string> log)
        {
            m_Settings = settings;
            m_Bowl = bowl;
            m_Body = body;
            m_Senses = senses;
            m_Story = story;
            m_Self = self;
            m_Player = player;
            m_Kill = kill;
            m_Log = log;
        }

        public Step Current => m_Step;

        /// <summary>Держится на воде (корень на высоте борта, тело в воде): не идёт по дну, не вылезает.</summary>
        public bool IsFloating => m_Step != Step.ToClimb && m_Step != Step.Climb && m_Step != Step.Done;

        /// <summary>Вылез на сушу (Climb_Out доиграл).</summary>
        public bool IsDone => m_Step == Step.Done;

        /// <summary>Сколько раз хватал (для проверки).</summary>
        public int GrabCount { get; private set; }

        /// <summary>Последняя хватка - игрока в воде (для проверки).</summary>
        public bool LastGrabWasDeep { get; private set; }

        /// <summary>Клип, которым вылезал (для проверки); пусто - перенёсся на точку.</summary>
        public string ClimbState { get; private set; }

        /// <summary>Начать в воде: корень на воде там, где стоит, плавает спокойно.</summary>
        public void Begin()
        {
            var position = m_Bowl.SwimPointNear(m_Self.position);
            m_Self.position = new Vector3(position.x, m_Bowl.RootY(position), position.z);
            m_HasStruck = false;
            StartDrift();
        }

        public void Tick(float deltaTime)
        {
            m_StepTime += deltaTime;

            if (m_Step == Step.Climb)
            {
                TickClimb();
                return;
            }

            if (m_Step == Step.Done)
            {
                return;
            }

            if (m_Story.IsWaterGone && m_Step != Step.ToClimb && m_Step != Step.Strike)
            {
                Go(Step.ToClimb, ClimbStart(), m_Settings.FastSwimSpeed);
                m_Log("вода слита - идёт к стенке вылезать");
            }

            if (m_Step == Step.ToClimb)
            {
                TickToClimb(deltaTime);
                return;
            }

            var player = m_Player();

            if (m_Step == Step.Strike)
            {
                TickStrike(player, deltaTime);
                return;
            }

            if (TickDeepPlayer(player, deltaTime))
            {
                return;
            }

            Listen(player, deltaTime);

            switch (m_Step)
            {
                case Step.Drift:
                    if (MoveTo(m_Target, m_Speed, deltaTime))
                    {
                        Go(Step.Pause, m_Self.position, 0f);
                        m_PauseSeconds = UnityEngine.Random.Range(m_Settings.DriftPauseMin, m_Settings.DriftPauseMax);
                    }

                    break;

                case Step.Pause:
                    Hold();

                    if (!m_Bowl.CanSwim(m_Self.position) || m_StepTime >= m_PauseSeconds)
                    {
                        StartDrift();
                    }

                    break;

                case Step.ToSound:
                    if (TryStartStrike(player))
                    {
                        break;
                    }

                    if (MoveTo(m_Target, m_Speed, deltaTime))
                    {
                        Go(Step.Watch, m_Self.position, 0f);
                    }

                    break;

                case Step.Watch:
                    Hold();

                    if (!TryStartStrike(player) && m_Step == Step.Watch && m_StepTime >= m_Settings.EdgeWatchSeconds)
                    {
                        StartDrift();
                    }

                    break;
            }
        }

        /// <summary>Сразу на сушу (загрузка, когда вода уже слита): стоит на Climb Out Point.</summary>
        public void SkipToLand()
        {
            m_Step = Step.Done;
        }

        // Игрок в воде глубже порога: плывёт к нему на полной скорости и хватает. Вышел мельче - отпускает.
        private bool TickDeepPlayer(Transform player, float deltaTime)
        {
            bool isDeep = player != null && !m_Senses.IsPlayerOut && m_Bowl.IsInWaterDeeper(player.position, m_Settings.DeepPlayerDepth);

            if (!isDeep)
            {
                if (m_Step == Step.DeepGrab)
                {
                    m_Log("игрок вышел из воды мельче порога - не хватает");
                    Go(Step.Watch, m_Self.position, 0f);
                }

                return false;
            }

            if (m_Step != Step.DeepGrab)
            {
                m_Log("игрок в воде - плывёт к нему на полной скорости");
                Go(Step.DeepGrab, m_Self.position, m_Settings.DeepPlayerSwimSpeed);
            }

            var offset = Flat(m_Self.position - player.position);
            var away = offset.sqrMagnitude > 0.0001f ? offset.normalized : -Flat(player.forward).normalized;

            if (offset.magnitude <= m_Settings.DeepKillDistance + DeepGrabSlack)
            {
                GrabInWater(away);
                return true;
            }

            m_Target = m_Bowl.ClampToSwim(player.position + away * m_Settings.DeepKillDistance);
            MoveTo(m_Target, m_Speed, deltaTime);
            return true;
        }

        // Хватка игрока в воде (Kill_PoolManager): корень на дне, но не ниже, чем нужно для лица над водой; лицом к игроку.
        private void GrabInWater(Vector3 away)
        {
            var position = m_Self.position;
            float faceY = m_Bowl.WaterY + m_Settings.DeepKillFaceAboveWater - m_Settings.DeepKillFaceHeight;
            position.y = Mathf.Max(m_Bowl.BottomY(position), faceY);
            m_Self.SetPositionAndRotation(position, Quaternion.LookRotation(-away, Vector3.up));
            m_Body.Swim(0f);
            Grab("схватил игрока в воде", true);
        }

        // Слух и долгое стояние у края: куда плыть.
        private void Listen(Transform player, float deltaTime)
        {
            if (m_Senses.TryHearPlayer(out var place))
            {
                m_HeardAt = m_Senses.Now;
                m_HeardPlace = place;
                GoToSound(place, "услышал игрока");
                return;
            }

            if (player != null && !m_Senses.IsPlayerOut && IsNearEdge(player.position) && IsWithin(player.position, m_Settings.EdgeSenseDistance))
            {
                m_LingerTime += deltaTime;

                if (m_LingerTime >= m_Settings.EdgeLingerSeconds)
                {
                    m_LingerTime = 0f;
                    m_HeardAt = m_Senses.Now;
                    m_HeardPlace = player.position;
                    GoToSound(player.position, "игрок долго стоит у края");
                    return;
                }
            }
            else
            {
                m_LingerTime = 0f;
            }

            var noise = m_Senses.LoudestNoise(m_Self.position) ?? m_Senses.ActiveLure(m_Self.position);

            if (noise != null && m_Step != Step.ToSound && m_Step != Step.Watch)
            {
                GoToSound(noise.Position, "шум");
            }
        }

        // К стенке точно напротив звука.
        private void GoToSound(Vector3 place, string why)
        {
            var target = m_Bowl.SwimPointNear(place);

            if (m_Step != Step.ToSound || (target - m_Target).sqrMagnitude > 0.25f)
            {
                m_Log($"{why} - плывёт к краю ({target.x:0.0}, {target.z:0.0})");
            }

            Go(Step.ToSound, target, m_Settings.FastSwimSpeed);
        }

        // Игрок слышен недавно, в досягаемости руки, а он у стенки точно напротив услышанного места - удар; не напротив - туда.
        private bool TryStartStrike(Transform player)
        {
            if (player == null || m_Senses.IsPlayerOut || m_Senses.Now - m_HeardAt > HeardMemorySeconds || !InReach(player))
            {
                return false;
            }

            var opposite = m_Bowl.SwimPointNear(m_HeardPlace);

            if (Flat(opposite - m_Self.position).magnitude > m_Settings.OppositeTolerance)
            {
                if (m_Step == Step.Watch)
                {
                    GoToSound(m_HeardPlace, "игрок не напротив");
                }

                return false;
            }

            Go(Step.Strike, m_Self.position, 0f);
            m_HasStruck = false;
            m_StrikeAxis = Flat(m_Self.forward).normalized;
            m_Body.Play(PoolManagerBody.SwimReachState, true);
            m_Log("поднимается из воды - удар рукой");
            return true;
        }

        private void TickStrike(Transform player, float deltaTime)
        {
            SetPosition(m_Self.position);

            // Знак: доворачивается за игроком; потом ось удара не меняется.
            if (m_StepTime <= m_Settings.AimUntilSecond)
            {
                Face(player, deltaTime);
                m_StrikeAxis = Flat(m_Self.forward).normalized;
            }

            if (!m_HasStruck && m_StepTime >= m_Settings.StrikeHitSecond)
            {
                m_HasStruck = true;

                if (player != null && !m_Senses.IsPlayerOut && IsInStrikeBand(player))
                {
                    Grab("достал рукой из воды", false);
                    return;
                }

                m_Log("промах - игрока нет в полосе руки");
            }

            if (m_StepTime >= m_Settings.StrikeSeconds)
            {
                Go(Step.Watch, m_Self.position, 0f);
            }
        }

        private void Grab(string why, bool isDeep)
        {
            GrabCount++;
            LastGrabWasDeep = isDeep;
            m_Log(why);
            m_Kill?.Invoke(isDeep);
        }

        // Досягаемость руки по полу: Arm Length при корне на высоте борта; ниже вода - по полу достаёт меньше (по высоте).
        private float Reach()
        {
            float arm = m_Settings.ArmLength;
            float lower = Mathf.Max(0f, m_Bowl.DeckY - m_Self.position.y);
            return arm > lower ? Mathf.Sqrt(arm * arm - lower * lower) : 0f;
        }

        private bool InReach(Transform player)
        {
            var offset = player.position - m_Self.position;
            return offset.y <= m_Settings.FloorHeight && Flat(offset).magnitude <= Reach();
        }

        // Игрок в полосе руки: вдоль оси удара не дальше руки, вбок не дальше Strike Half Width + Player Radius.
        private bool IsInStrikeBand(Transform player)
        {
            var offset = player.position - m_Self.position;

            if (offset.y > m_Settings.FloorHeight)
            {
                return false;
            }

            var flat = Flat(offset);
            float along = Vector3.Dot(flat, m_StrikeAxis);
            float side = Vector3.Cross(m_StrikeAxis, flat).magnitude;
            return along >= 0f && along <= Reach() && side <= m_Settings.StrikeHalfWidth + m_Settings.PlayerRadius;
        }

        private bool IsNearEdge(Vector3 point)
        {
            return !m_Bowl.ContainsXZ(point) && m_Bowl.DistanceToEdge(point) <= m_Settings.ReachEdgeDistance;
        }

        private bool IsWithin(Vector3 point, float distance)
        {
            return Flat(point - m_Self.position).sqrMagnitude <= distance * distance;
        }

        private void StartDrift()
        {
            Go(Step.Drift, m_Bowl.RandomSwimPoint(), m_Settings.CalmSwimSpeed);
        }

        private void Go(Step step, Vector3 target, float speed)
        {
            if (m_Step != step)
            {
                m_StepTime = 0f;
            }

            m_Step = step;
            m_Target = target;
            m_Speed = speed;
        }

        // Плывёт к точке (по дну - идёт, если isWalking); true - доплыл.
        private bool MoveTo(Vector3 target, float speed, float deltaTime, bool isWalking = false)
        {
            var position = m_Self.position;
            var offset = Flat(target - position);
            float distance = offset.magnitude;

            if (distance <= ArriveDistance)
            {
                SetPosition(new Vector3(target.x, 0f, target.z));
                Animate(0f, isWalking);
                return true;
            }

            float step = Mathf.Min(distance, speed * deltaTime);
            SetPosition(position + offset / distance * step);
            Turn(offset, deltaTime);
            Animate(speed, isWalking);
            return false;
        }

        private void Animate(float speed, bool isWalking)
        {
            if (isWalking)
            {
                m_Body.WalkFree(speed);
            }
            else
            {
                m_Body.Swim(speed);
            }
        }

        private void Hold()
        {
            SetPosition(m_Self.position);
            m_Body.Swim(0f);
        }

        private void SetPosition(Vector3 point)
        {
            m_Self.position = new Vector3(point.x, m_Bowl.RootY(point), point.z);
        }

        private void Turn(Vector3 direction, float deltaTime)
        {
            direction.y = 0f;

            if (direction.sqrMagnitude < 0.0001f)
            {
                return;
            }

            var rotation = Quaternion.LookRotation(direction.normalized, Vector3.up);
            m_Self.rotation = Quaternion.RotateTowards(m_Self.rotation, rotation, m_Settings.SwimTurnSpeed * deltaTime);
        }

        private void Face(Transform player, float deltaTime)
        {
            if (player != null)
            {
                Turn(player.position - m_Self.position, deltaTime);
            }
        }

        private static Vector3 Flat(Vector3 vector)
        {
            vector.y = 0f;
            return vector;
        }

        // Где он стоит на дне перед Climb_Out: Climb Out Start Behind позади Climb Out Point (в чаше, у стенки).
        private Vector3 ClimbStart()
        {
            var point = m_Bowl.ClimbOutPoint;

            if (point == null)
            {
                return m_Bowl.DeepEnd;
            }

            return point.position - Flat(point.forward).normalized * m_Settings.ClimbOutStartBehind;
        }

        // К стенке: где ещё глубоко - плывёт, по дну - идёт; дошёл - лицом к стене и вылезает.
        private void TickToClimb(float deltaTime)
        {
            bool isWalking = !m_Bowl.CanSwim(m_Self.position);
            float speed = isWalking ? m_Settings.BottomWalkSpeed : m_Settings.FastSwimSpeed;

            if (MoveTo(m_Target, speed, deltaTime, isWalking))
            {
                StartClimb();
            }
        }

        private void StartClimb()
        {
            var point = m_Bowl.ClimbOutPoint;
            float depth = m_Bowl.DeckY - m_Bowl.BottomY(m_Self.position);
            bool isLow = depth < m_Settings.ClimbOutLowFromDepth;
            var clip = isLow ? m_Settings.ClimbOutLow : m_Settings.ClimbOut;
            Go(Step.Climb, m_Self.position, 0f);

            if (point != null)
            {
                m_Self.SetPositionAndRotation(point.position, Quaternion.LookRotation(Flat(point.forward).normalized, Vector3.up));
            }

            m_ClimbSeconds = PoolManagerBody.Length(clip, 0f);
            ClimbState = clip != null ? (isLow ? PoolManagerBody.ClimbOutLowState : PoolManagerBody.ClimbOutState) : string.Empty;

            if (clip != null)
            {
                m_Body.Play(ClimbState, true, 0.1f);
            }

            m_Log($"вылезает из чаши (дно на {depth:0.00} м ниже борта, {(clip != null ? ClimbState : "без клипа")})");
        }

        private void TickClimb()
        {
            if (m_StepTime >= m_ClimbSeconds)
            {
                m_Step = Step.Done;
                m_Log("вылез на борт");
            }
        }
    }
}
