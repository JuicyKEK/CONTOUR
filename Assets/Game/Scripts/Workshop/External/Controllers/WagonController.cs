using System;
using System.Linq;
using Game.Scripts.Contracts;
using Game.Scripts.Workshop.Runtime.Core;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.Workshop.Controllers
{
    /// <summary>
    /// Вагон, который откатывается по рельсам, когда перевели стрелку: трогается, катится, ударяется в упор и остаётся там.
    /// Путь - точки сцены на оси пути; первая точка - место, где вагон стоит, её ставить не нужно. Вагон лежит на пути двумя
    /// колёсными парами и сам поворачивает на изгибах, колёса крутятся по пройденному расстоянию.
    /// Задавить он не может: игрок оказался впереди - вагон тормозит, стоит и ждёт, пока путь освободится.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(130)]
    public class WagonController : StoryMechanism, IUpdateSequence
    {
        [Header("Вагон")]
        [Tooltip("Вагон: длина вдоль его оси X, опора внизу по центру.")]
        [SerializeField] private Transform m_Wagon;
        [Tooltip("Начало имени колёсных пар в модели вагона: крутятся вокруг своей оси Z.")]
        [SerializeField] private string m_WheelName = "Wheelset";
        [Tooltip("Расстояние между колёсными парами, м.")]
        [SerializeField, Min(0.1f)] private float m_WheelBase = 3.4f;
        [SerializeField, Min(0.05f)] private float m_WheelRadius = 0.475f;
        [Tooltip("Длина и ширина вагона, м: впереди него проверяется место для игрока.")]
        [SerializeField] private Vector2 m_Size = new(6f, 2.9f);

        [Header("Путь")]
        [Tooltip("Точки на оси пути по порядку, на уровне опоры вагона. Последняя - где он остановится.")]
        [SerializeField] private Transform[] m_Path = Array.Empty<Transform>();

        [Header("Движение")]
        [Tooltip("Через сколько секунд после стрелки трогается.")]
        [SerializeField, Min(0f)] private float m_StartDelay = 1.2f;
        [Tooltip("Разгон, м/с за секунду.")]
        [SerializeField, Min(0.01f)] private float m_Acceleration = 0.35f;
        [SerializeField, Min(0.1f)] private float m_MaxSpeed = 1.7f;
        [Tooltip("За сколько метров до последней точки начинает замедляться, чтобы встать мягко. 0 - не замедляется, доезжает до упора на ходу.")]
        [SerializeField, Min(0f)] private float m_StopDistance;

        [Header("Игрок на пути")]
        [Tooltip("Ближе этого перед вагоном игрок - вагон тормозит, м.")]
        [SerializeField, Min(0.5f)] private float m_SafeDistance = 2.2f;
        [Tooltip("Насколько резко тормозит, м/с за секунду.")]
        [SerializeField, Min(0.5f)] private float m_Braking = 4f;

        [Inject(IsOptional = true)] private IPlayerLocator m_PlayerLocator;

        private readonly ReactiveProperty<bool> m_IsRolling = new(false);
        private readonly Subject<Unit> m_Stopped = new();
        private Transform[] m_Wheels;
        private TrackPath m_Track;
        private Quaternion m_StartRotation;
        private float m_Direction = 1f;
        private float m_Position;
        private float m_Speed;
        private float m_Delay;

        /// <summary>Едет или ждёт, пока игрок сойдёт с пути.</summary>
        public ReadOnlyReactiveProperty<bool> IsRolling => m_IsRolling;

        /// <summary>Доехал и ударился в упор.</summary>
        public Observable<Unit> Stopped => m_Stopped;

        /// <summary>Скорость в долях наибольшей.</summary>
        public float SpeedShare => m_Speed / m_MaxSpeed;

        public override void MethodInit()
        {
            m_StartRotation = m_Wagon.rotation;
            m_Wheels = m_Wagon.GetComponentsInChildren<Transform>().Where(part => part != m_Wagon && part.name.StartsWith(m_WheelName)).ToArray();
            m_Track = new TrackPath(m_Path.Where(point => point != null).Select(point => point.position).Prepend(m_Wagon.position));

            // Каким концом вперёд едет: вагон мог стоять на пути любой стороной.
            m_Direction = Vector3.Dot(m_Wagon.right, m_Track.GetPoint(1f) - m_Track.GetPoint(0f)) >= 0f ? 1f : -1f;
        }

        public void CustomUpdate()
        {
            if (!m_IsRolling.Value)
            {
                return;
            }

            m_Delay -= Time.deltaTime;

            if (m_Delay > 0f)
            {
                return;
            }

            float target = IsPlayerAhead() ? 0f : GetRunSpeed();
            m_Speed = Mathf.MoveTowards(m_Speed, target, (target > m_Speed ? m_Acceleration : m_Braking) * Time.deltaTime);
            float step = Mathf.Min(m_Speed * Time.deltaTime, m_Track.Length - m_Position);
            m_Position += step;
            Place();
            TurnWheels(step);

            if (m_Position < m_Track.Length)
            {
                return;
            }

            m_IsRolling.Value = false;
            m_Stopped.OnNext(Unit.Default);
        }

        protected override void PlayMotion()
        {
            m_Delay = m_StartDelay;
            m_IsRolling.Value = true;
        }

        protected override void SetFinished()
        {
            m_Position = m_Track.Length;
            Place();
        }

        private void Place()
        {
            float half = m_WheelBase * 0.5f;
            var front = m_Track.GetPoint(m_Position + half);
            var rear = m_Track.GetPoint(m_Position - half);
            var rotation = Quaternion.LookRotation(front - rear) * Quaternion.Euler(0f, -90f * m_Direction, 0f);

            // Стоял чуть неровно - выравнивается за первый метр, без рывка.
            m_Wagon.SetPositionAndRotation((front + rear) * 0.5f, Quaternion.Slerp(m_StartRotation, rotation, m_Position));
        }

        private void TurnWheels(float step)
        {
            float angle = -step * m_Direction / m_WheelRadius * Mathf.Rad2Deg;

            foreach (var wheel in m_Wheels)
            {
                wheel.localRotation *= Quaternion.AngleAxis(angle, Vector3.forward);
            }
        }

        /// <summary>
        /// Скорость на этом месте пути. У остановки падает плавно, но не до нуля: последние сантиметры вагон доползает сам.
        /// </summary>
        private float GetRunSpeed()
        {
            return m_StopDistance > 0f
                ? m_MaxSpeed * Mathf.Clamp(Mathf.Sqrt((m_Track.Length - m_Position) / m_StopDistance), 0.05f, 1f)
                : m_MaxSpeed;
        }

        private bool IsPlayerAhead()
        {
            var player = m_PlayerLocator?.PlayerTransform;

            if (player == null)
            {
                return false;
            }

            var local = m_Wagon.InverseTransformPoint(player.position);
            float ahead = local.x * m_Direction - m_Size.x * 0.5f;

            // Чуть глубже переднего края: игрок мог прижаться к самому вагону. По высоте - не этажом ниже.
            return ahead > -0.6f && ahead < m_SafeDistance && Mathf.Abs(local.z) < m_Size.y * 0.5f + 0.5f && Mathf.Abs(local.y) < 2.5f;
        }

        private void OnDestroy()
        {
            m_IsRolling.Dispose();
            m_Stopped.Dispose();
        }

        private void OnDrawGizmos()
        {
            if (m_Wagon == null)
            {
                return;
            }

            Gizmos.color = new Color(0.95f, 0.45f, 0.1f);
            var previous = m_Wagon.position;

            foreach (var point in m_Path)
            {
                if (point == null)
                {
                    continue;
                }

                Gizmos.DrawLine(previous, point.position);
                Gizmos.DrawWireSphere(point.position, 0.15f);
                previous = point.position;
            }
        }
    }
}
