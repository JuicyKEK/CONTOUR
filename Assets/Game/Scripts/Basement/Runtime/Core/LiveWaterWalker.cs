using Game.Scripts.Audio.Footsteps;
using Game.Scripts.Basement.Runtime.Data;
using UnityEngine;

namespace Game.Scripts.Basement.Runtime.Core
{
    /// <summary>
    /// Чем идущий толкает живую воду: телом, идущей ногой и ударом стопы. Ног у игрока нет, поэтому они считаются по его
    /// ходу и по настоящим шагам (IPlayerSteps). Монстр переступает по пройденному пути, об ударах его стоп сообщает
    /// WaterStepsView. Сила, место и размер каждого шага немного разные.
    /// </summary>
    public sealed class LiveWaterWalker
    {
        // Дальше этого за кадр (м) - игрока перенесли, а не он прошёл.
        private const float TeleportDistance = 1.5f;
        private const float StandSpeed = 0.25f;
        // Обычный шаг, м/с: с ним сравнивается сила ног.
        private const float WalkSpeed = 2.5f;
        // Быстрее этого шаг длинный, как на бегу, м/с.
        private const float RunSpeed = 3.5f;
        // Дальше этого нога от тела не отстаёт, м: пришёл с сухого пола, где шаги не считались, - ставится заново.
        private const float MaxLag = 1.6f;
        // Поворот на месте, после которого ноги переступают, градусы.
        private const float ShuffleAngle = 55f;

        private readonly LiveWaterSettings m_Settings;
        private readonly LiveWater m_Water;
        private readonly int m_Body;
        private readonly bool m_IsSelfPaced;
        private readonly System.Random m_Random = new();
        private readonly Vector2[] m_Feet = new Vector2[2];
        private readonly float[] m_LegForces = new float[2];
        private Vector2 m_Position;
        private Vector2 m_Direction = Vector2.up;
        private float m_Speed;
        private float m_Yaw;
        private float m_Turned;
        private float m_Travel;
        private float m_Stride = 1.2f;
        private float m_Surge = 1f;
        private Vector2 m_PushPoint;
        private float m_StandTime;
        private float m_StirTime;
        private int m_SwingFoot;
        private float m_Submersion;
        private bool m_IsPlaced;

        /// <param name="settings">Числа живой воды.</param>
        /// <param name="water">Вода, которую он толкает.</param>
        /// <param name="body">Его место в расчёте: 0 - игрок, дальше монстры, меньше LiveWater.BodyCapacity.</param>
        /// <param name="isSelfPaced">Переступает сам, по пройденному пути: Plant никто не зовёт.</param>
        public LiveWaterWalker(LiveWaterSettings settings, LiveWater water, int body = 0, bool isSelfPaced = false)
        {
            m_Settings = settings;
            m_Water = water;
            m_Body = body;
            m_IsSelfPaced = isSelfPaced;
        }

        /// <summary>Где сейчас идущая нога: оттуда же летят брызги.</summary>
        public Vector2 StepPoint => m_Feet[m_SwingFoot];

        public void Update(Transform body, float level, float deltaTime)
        {
            var world = body.position;
            var position = new Vector2(world.x, world.z);
            var moved = position - m_Position;
            float yaw = body.eulerAngles.y;

            if (!m_IsPlaced || moved.sqrMagnitude > TeleportDistance * TeleportDistance)
            {
                Place(position, yaw);
                return;
            }

            // По щиколотку вода слушается слабее, чем по колено; на сухом полу не слушается совсем.
            m_Submersion = Mathf.Clamp01((level - world.y) / 0.3f);
            m_Position = position;
            float speed = moved.magnitude / deltaTime;
            m_Speed = Mathf.Lerp(m_Speed, speed, 1f - Mathf.Exp(-14f * deltaTime));
            m_Travel += moved.magnitude;

            if (speed > StandSpeed)
            {
                m_Direction = Vector2.Lerp(m_Direction, moved.normalized, 1f - Mathf.Exp(-16f * deltaTime));
                m_Direction = m_Direction.sqrMagnitude > 0.01f ? m_Direction.normalized : moved.normalized;
                m_StandTime = 0f;
            }
            else
            {
                m_StandTime += deltaTime;
            }

            if (m_IsSelfPaced && m_Travel >= m_Stride)
            {
                m_Stride = m_Speed > RunSpeed ? 1.8f : 1.2f;
                ChangeFoot();
            }

            Push(moved);
            MoveFeet(deltaTime);
            Stir(deltaTime);
            Turn(yaw);
        }

        /// <summary>Нога ступила.</summary>
        public void Plant(PlayerGait gait, float strength)
        {
            if (!m_IsPlaced)
            {
                return;
            }

            m_Stride = gait switch
            {
                PlayerGait.Sprint => 1.8f,
                PlayerGait.Crouch => 0.8f,
                _ => 1.2f
            };

            if (gait == PlayerGait.Landing)
            {
                Splash(m_Position, strength * m_Submersion, 0.2f);
                StartStep();
            }
            else
            {
                Splash(m_Feet[m_SwingFoot], strength * m_Submersion, gait == PlayerGait.Sprint ? 0.14f : 0.11f);
                ChangeFoot();
            }
        }

        public void Forget()
        {
            m_IsPlaced = false;
        }

        private void ChangeFoot()
        {
            m_SwingFoot = 1 - m_SwingFoot;
            StartStep();
        }

        private void StartStep()
        {
            m_Travel = 0f;
            m_Surge = 1f + 0.5f * Spread() * m_Settings.Variety;
        }

        private void Place(Vector2 position, float yaw)
        {
            m_Position = position;
            m_Yaw = yaw;
            m_Turned = 0f;
            m_Speed = 0f;
            m_Travel = 0f;
            m_Direction = new Vector2(Mathf.Sin(yaw * Mathf.Deg2Rad), Mathf.Cos(yaw * Mathf.Deg2Rad));
            m_Feet[0] = position + Side(0);
            m_Feet[1] = position + Side(1);
            m_PushPoint = position;
            m_IsPlaced = true;
        }

        // Воду толкает нога, вынесенная вперёд, а за ней тело: на каждый шаг свой толчок, то левее, то правее.
        private void Push(Vector2 moved)
        {
            var side = Side(m_SwingFoot) * 0.8f;
            float ahead = Mathf.Min(m_Speed / WalkSpeed, 1.3f) * m_Settings.FootAhead * 0.7f;
            var point = Vector2.Lerp(m_PushPoint + moved, m_Position + side + m_Direction * ahead, 0.2f);
            var from = point - moved;
            m_PushPoint = point;

            if (m_Submersion <= 0f || moved.sqrMagnitude < 1e-8f)
            {
                return;
            }

            float swing = Mathf.Sin(Mathf.PI * Mathf.Clamp01(m_Travel / m_Stride));
            m_Water.PushBody(m_Body, from, point, m_Submersion * m_Surge * (0.5f + 0.9f * swing * swing));
        }

        // Одна нога стоит на дне, другая идёт вперёд и толкает воду перед собой. Встал - ноги сходятся под телом.
        private void MoveFeet(float deltaTime)
        {
            bool isStanding = m_StandTime > 0.12f;

            for (int i = 0; i < m_Feet.Length; i++)
            {
                if ((m_Feet[i] - m_Position).sqrMagnitude > MaxLag * MaxLag)
                {
                    m_Feet[i] = m_Position + Side(i);
                    m_LegForces[i] = 0f;
                    continue;
                }

                if (!isStanding && i != m_SwingFoot)
                {
                    m_LegForces[i] = 0f;
                    continue;
                }

                float ahead = isStanding ? 0f : m_Settings.FootAhead * Mathf.Clamp(m_Speed / WalkSpeed, 0.4f, 1.5f);
                var target = m_Position + Side(i) + m_Direction * ahead;
                // К концу шага нога догоняет свою точку, в начале ещё отрывается от дна.
                float hurry = isStanding ? 6f : Mathf.Lerp(3f, 22f, Mathf.Clamp01(m_Travel / m_Stride));
                var from = m_Feet[i];
                var to = Vector2.Lerp(from, target, 1f - Mathf.Exp(-hurry * deltaTime));

                // Нога не отстаёт от тела дальше, чем может.
                if ((to - m_Position).sqrMagnitude > 0.81f)
                {
                    to = m_Position + (to - m_Position).normalized * 0.9f;
                }

                m_Feet[i] = to;

                if (m_Submersion > 0f)
                {
                    float force = Mathf.Clamp((to - from).magnitude / deltaTime / WalkSpeed, 0f, 1.4f);
                    // Нога берёт воду постепенно: сразу в полную силу на её месте оставалась бы яма.
                    m_LegForces[i] = Mathf.Lerp(m_LegForces[i], force, 1f - Mathf.Exp(-7f * deltaTime));
                    m_Water.MoveLeg(m_Body, i, from, to, m_Settings.LegHeight * m_LegForces[i] * m_Submersion, m_Settings.LegRadius);
                }
            }
        }

        // За телом вода взбаламучена: мелкие неровные всплески в случайных местах.
        private void Stir(float deltaTime)
        {
            if (m_Submersion <= 0f || m_Speed < StandSpeed)
            {
                return;
            }

            m_StirTime -= deltaTime * Mathf.Clamp(m_Speed / WalkSpeed, 0.3f, 2f);

            if (m_StirTime > 0f)
            {
                return;
            }

            m_StirTime = 0.05f + 0.09f * Next();
            var behind = m_Position - m_Direction * (0.1f + 0.35f * Next()) + new Vector2(Spread(), Spread()) * 0.28f;
            float strength = 0.3f * Mathf.Clamp(m_Speed / WalkSpeed, 0.2f, 1.5f) * m_Submersion * m_Settings.Variety;
            m_Water.Hit(behind, strength * Spread(), 0.07f + 0.07f * Next());
        }

        // Повернулся на месте - ноги переступили.
        private void Turn(float yaw)
        {
            m_Turned += Mathf.DeltaAngle(m_Yaw, yaw);
            m_Yaw = yaw;

            if (Mathf.Abs(m_Turned) < ShuffleAngle)
            {
                return;
            }

            m_Turned = 0f;

            if (m_Submersion <= 0f || m_StandTime <= 0f)
            {
                return;
            }

            float angle = yaw * Mathf.Deg2Rad;
            m_Direction = new Vector2(Mathf.Sin(angle), Mathf.Cos(angle));
            m_SwingFoot = 1 - m_SwingFoot;
            Splash(m_Position + Side(m_SwingFoot), 0.4f * m_Submersion, 0.1f);
        }

        // Стопа входит в воду не ровным кругом: главный удар и два поменьше рядом.
        private void Splash(Vector2 point, float strength, float radius)
        {
            if (strength <= 0f)
            {
                return;
            }

            float variety = m_Settings.Variety;
            var side = new Vector2(-m_Direction.y, m_Direction.x);
            m_Water.Hit(point + new Vector2(Spread(), Spread()) * 0.05f * variety, strength * (1f + 0.45f * Spread() * variety),
                radius * (1f + 0.35f * Spread() * variety));
            m_Water.Hit(point + m_Direction * (0.1f + 0.08f * Next()) + side * (0.14f * Spread() * variety),
                -0.5f * strength * (1f + 0.6f * Spread() * variety), radius * (0.7f + 0.4f * Next()));
            m_Water.Hit(point - m_Direction * (0.08f + 0.12f * Next()) + side * (0.2f * Spread() * variety),
                0.4f * strength * (1f + 0.8f * Spread() * variety), radius * (0.6f + 0.4f * Next()));
        }

        private Vector2 Side(int foot)
        {
            var side = new Vector2(-m_Direction.y, m_Direction.x) * m_Settings.FootSide;
            return foot == 0 ? side : -side;
        }

        // 0..1
        private float Next() => (float)m_Random.NextDouble();

        // -1..1
        private float Spread() => Next() * 2f - 1f;
    }
}
