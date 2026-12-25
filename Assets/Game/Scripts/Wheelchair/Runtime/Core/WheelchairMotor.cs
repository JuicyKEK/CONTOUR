using UnityEngine;

namespace Game.Scripts.Wheelchair.Core
{
    /// <summary>
    /// Ход кресла-каталки, которое катит игрок: танковое управление, повороты вокруг середины задней оси, вдоль стен
    /// скользит, на лестницу и в дыру не едет. Только расчёт: где кресло и где за ним стоит игрок. Кресло стоит на полу
    /// ровно - поворот только вокруг вертикали.
    /// </summary>
    public sealed class WheelchairMotor
    {
        // Дольше этого (с) кадр не считается: при подвисании кресло не прыгает.
        private const float MaxFrameTime = 0.1f;
        // Кадр делится на части не длиннее этой (с): за часть кресло не проскакивает тонкую стену.
        private const float MaxPartTime = 0.02f;
        // Прошли меньше этой доли пути, который собирались, - встали.
        private const float StopShare = 0.2f;
        // С какой долей скорости поворота кресло само выравнивается, если его зажало между стенами наискосок.
        private const float AlignShare = 0.5f;
        // Как быстро кресло поднимается и опускается вслед за полом, м/с.
        private const float FloorFollowSpeed = 0.6f;

        private readonly WheelchairMotorSettings m_Settings;
        private readonly WheelchairSurroundings m_Surroundings;
        private readonly Vector3 m_StandPoint;
        private readonly Vector3 m_Axle;
        private readonly Vector3[] m_Wheels;
        private float m_Speed;
        private float m_TurnSpeed;

        public WheelchairMotor(WheelchairMotorSettings settings, WheelchairSurroundings surroundings)
        {
            m_Settings = settings;
            m_Surroundings = surroundings;
            m_StandPoint = new Vector3(0f, 0f, settings.StandZ);
            m_Axle = new Vector3(0f, 0f, settings.RearWheel.y);
            m_Wheels = new[]
            {
                new Vector3(settings.RearWheel.x, 0f, settings.RearWheel.y),
                new Vector3(-settings.RearWheel.x, 0f, settings.RearWheel.y),
                new Vector3(settings.FrontWheel.x, 0f, settings.FrontWheel.y),
                new Vector3(-settings.FrontWheel.x, 0f, settings.FrontWheel.y)
            };
        }

        public Vector3 Position { get; private set; }
        public Quaternion Rotation { get; private set; } = Quaternion.identity;

        /// <summary>
        /// На сколько градусов кресло повернулось за последний шаг (больше нуля - вправо).
        /// </summary>
        public float Turned { get; private set; }

        /// <summary>
        /// Точка пола за ручками, где стоит игрок.
        /// </summary>
        public Vector3 StandPosition => Position + Rotation * m_StandPoint;

        /// <summary>
        /// Начать с места, где кресло стоит. False - под колёсами или под игроком нет ровного пола, ехать оно не сможет.
        /// </summary>
        public bool Begin(Vector3 position, Quaternion rotation)
        {
            Position = position;
            Rotation = rotation;
            Stop();
            return TryGetFloor(position, rotation, out _);
        }

        public void Stop()
        {
            m_Speed = 0f;
            m_TurnSpeed = 0f;
            Turned = 0f;
        }

        /// <summary>
        /// Игрок не за ручками: его перенесли или он провалился.
        /// </summary>
        public bool IsBodyLost(Vector3 body)
        {
            return (body - StandPosition).sqrMagnitude > m_Settings.LostBodyDistance * m_Settings.LostBodyDistance;
        }

        /// <summary>
        /// Шаг за кадр: input - клавиши движения (x - вправо, y - вперёд), body - где сейчас тело игрока. Возвращает скорость
        /// удара, если кресло с ходу упёрлось, иначе 0.
        /// </summary>
        public float Step(Vector2 input, float deltaTime, Vector3 body)
        {
            Turned = 0f;
            float bump = ReturnToBody(body);
            deltaTime = Mathf.Min(deltaTime, MaxFrameTime);
            Accelerate(input, deltaTime);

            if (m_Speed == 0f && m_TurnSpeed == 0f)
            {
                return bump;
            }

            var axle = Position + Rotation * m_Axle;
            int parts = Mathf.Max(1, Mathf.CeilToInt(deltaTime / MaxPartTime));
            float partTime = deltaTime / parts;

            for (int i = 0; i < parts; i++)
            {
                if (!MovePart(partTime))
                {
                    break;
                }
            }

            return Mathf.Max(bump, Settle(Position + Rotation * m_Axle - axle, deltaTime));
        }

        // Тело игрока упёрлось и отстало - кресло встаёт и возвращается к нему.
        private float ReturnToBody(Vector3 body)
        {
            var lag = body - StandPosition;
            lag.y = 0f;

            if (lag.sqrMagnitude <= m_Settings.MaxBodyLag * m_Settings.MaxBodyLag)
            {
                return 0f;
            }

            float bump = GetBump(m_Speed);
            Position += lag;
            m_Speed = 0f;
            m_TurnSpeed = 0f;
            return bump;
        }

        private void Accelerate(Vector2 input, float deltaTime)
        {
            input = ToSquare(input);
            float speed = input.y * (input.y >= 0f ? m_Settings.ForwardSpeed : m_Settings.BackwardSpeed);
            float turnSpeed = input.x * m_Settings.TurnSpeed;
            float share = deltaTime / m_Settings.AccelerationSeconds;
            m_Speed = Mathf.MoveTowards(m_Speed, speed, m_Settings.ForwardSpeed * share);
            m_TurnSpeed = Mathf.MoveTowards(m_TurnSpeed, turnSpeed, m_Settings.TurnSpeed * share);
        }

        /// <summary>
        /// Вместе с поворотом не помещается - едет без него; зажало наискосок - едет, выравниваясь; иначе только
        /// поворачивает. False - стоит, где стояло.
        /// </summary>
        private bool MovePart(float deltaTime)
        {
            if (TryMove(m_Speed, m_TurnSpeed, deltaTime, out bool isJammed))
            {
                return true;
            }

            if (m_Speed == 0f)
            {
                return false;
            }

            if (m_TurnSpeed != 0f && TryMove(m_Speed, 0f, deltaTime, out isJammed))
            {
                return true;
            }

            float align = m_Settings.TurnSpeed * AlignShare;

            if (isJammed && (TryMove(m_Speed, align, deltaTime, out _) || TryMove(m_Speed, -align, deltaTime, out _)))
            {
                return true;
            }

            return m_TurnSpeed != 0f && TryMove(0f, m_TurnSpeed, deltaTime, out _);
        }

        // isJammed - не помещается между препятствиями (а не остановил пол).
        private bool TryMove(float speed, float turnSpeed, float deltaTime, out bool isJammed)
        {
            float turn = turnSpeed * deltaTime;
            var rotation = Rotation * Quaternion.AngleAxis(turn, Vector3.up);
            var axle = Position + Rotation * m_Axle + rotation * Vector3.forward * (speed * deltaTime);
            var position = axle - rotation * m_Axle;

            isJammed = !m_Surroundings.TryPushOut(ref position, rotation);

            if (isJammed || !TryGetFloor(position, rotation, out float floor))
            {
                return false;
            }

            position.y = Mathf.MoveTowards(position.y, floor, FloorFollowSpeed * deltaTime);
            Position = position;
            Rotation = rotation;
            Turned += turn;
            return true;
        }

        // Пол под всеми колёсами и под игроком есть и почти на высоте кресла. floor - средняя высота под колёсами.
        private bool TryGetFloor(Vector3 position, Quaternion rotation, out float floor)
        {
            floor = 0f;

            foreach (var wheel in m_Wheels)
            {
                if (!IsOnFloor(position, rotation * wheel, out float height))
                {
                    return false;
                }

                floor += height / m_Wheels.Length;
            }

            return IsOnFloor(position, rotation * m_StandPoint, out _);
        }

        private bool IsOnFloor(Vector3 position, Vector3 offset, out float height)
        {
            return m_Surroundings.TryFindFloor(position + offset, out height) &&
                   Mathf.Abs(height - position.y) <= m_Settings.MaxFloorStep;
        }

        /// <summary>
        /// Скорость - из того, что кресло прошло на самом деле: упёрлось - дальше разгоняется с места. Вдоль стены оно едет
        /// медленнее, но разгон не теряет.
        /// </summary>
        private float Settle(Vector3 moved, float deltaTime)
        {
            float bump = 0f;
            float speed = Vector3.Dot(moved, Rotation * Vector3.forward) / deltaTime;

            if (speed * Mathf.Sign(m_Speed) < Mathf.Abs(m_Speed) * StopShare)
            {
                bump = GetBump(m_Speed);
                m_Speed = 0f;
            }

            if (Mathf.Abs(Turned / deltaTime) < Mathf.Abs(m_TurnSpeed) * StopShare)
            {
                m_TurnSpeed = 0f;
            }

            return bump;
        }

        private float GetBump(float speed)
        {
            return Mathf.Abs(speed) >= m_Settings.BumpSpeed ? Mathf.Abs(speed) : 0f;
        }

        // Клавиши по диагонали дают (0,7; 0,7) - для танкового хода нужны полный ход и полный поворот сразу.
        private static Vector2 ToSquare(Vector2 input)
        {
            float max = Mathf.Max(Mathf.Abs(input.x), Mathf.Abs(input.y));
            return max > 0f ? input * (Mathf.Min(1f, input.magnitude) / max) : Vector2.zero;
        }
    }
}
