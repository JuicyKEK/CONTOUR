using Game.Scripts.Contracts;
using Game.Scripts.InteractionObjects.Controllers;
using Game.Scripts.Player.Runtime.Interfaces;
using Game.Scripts.PlayerHands.Runtime.Data;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.PlayerHands.View
{
    /// <summary>
    /// Игрок сам подступает к предмету, который толкает плечом (удержание E, <see cref="InteractionHold"/>): берутся за него с
    /// полутора метров, а плечом оттуда не достать. Тело ведёт движение игрока (<see cref="IPlayerPush"/>), поэтому стены и
    /// мебель останавливают, а после падения предмета игрок остаётся там, куда дошёл. Пока подступает, клавиши движения не
    /// действуют, сидел - встаёт. Отпустили E, игрока схватили или предмет упал - шаг прекращается.
    /// </summary>
    [JDIMonoController]
    public class InteractionHoldStepUpView : MonoBehaviour, IPlayerPushTarget
    {
        [Inject(IsOptional = true)] private IPlayerPush m_PlayerPush;
        [Inject(IsOptional = true)] private IPlayerLocator m_PlayerLocator;

        [SerializeField] private InteractionHold m_Hold;
        [Tooltip("Точка, к которой прижимается плечо (вид хвата Shoulder).")]
        [SerializeField] private HandGrip m_Grip;

        [Tooltip("На каком расстоянии от глаз до этой точки остановиться, м (по полу, поперёк предмета). Уже ближе - вперёд не идёт.")]
        [SerializeField, Min(0f)] private float m_Distance = 0.52f;
        [Tooltip("За сколько секунд подступает. Как поворот головы в InteractionHoldShoulderPushCameraView.")]
        [SerializeField, Min(0.05f)] private float m_Duration = 0.5f;

        private readonly CompositeDisposable m_Disposables = new();
        private Transform m_Player;
        private float m_Path;
        private float m_Time;
        private float m_Share;
        private bool m_IsStepping;

        private void Start()
        {
            if (m_Hold == null || m_Grip == null)
            {
                Debug.LogWarning($"[{nameof(InteractionHoldStepUpView)}] {name}: не назначены действие или точка плеча.", this);
                return;
            }

            m_Hold.IsHolding
                .Skip(1)
                .Subscribe(OnHoldingChanged)
                .AddTo(m_Disposables);
        }

        private void OnHoldingChanged(bool isHolding)
        {
            if (isHolding)
            {
                Begin();
                return;
            }

            End();
        }

        private void Begin()
        {
            m_Player = m_PlayerLocator?.PlayerTransform;

            // Сцена без игрока.
            if (m_PlayerPush == null || m_Player == null)
            {
                return;
            }

            m_Path = GetPath().magnitude;
            m_Time = 0f;
            m_Share = 0f;
            m_IsStepping = true;
            m_PlayerPush.BeginPush(this);
        }

        private void End()
        {
            if (!m_IsStepping)
            {
                return;
            }

            m_IsStepping = false;

            // Игрока могли удалить вместе со сценой.
            if (m_Player != null)
            {
                m_PlayerPush.EndPush();
            }
        }

        public Vector3 PushStep(Vector2 input, float deltaTime)
        {
            m_Time += deltaTime;
            float share = Mathf.SmoothStep(0f, 1f, m_Time / m_Duration);
            // Шаг - от всего пути, а не от остатка: задержался о мебель - не догоняет рывком.
            Vector3 position = m_Player.position + Vector3.ClampMagnitude(GetPath(), m_Path * (share - m_Share));
            m_Share = share;

            if (m_Time >= m_Duration)
            {
                End();
            }

            return position;
        }

        public void PushStopped()
        {
        }

        /// <summary>
        /// Сколько ещё идти по полу: вперёд - пока точка дальше m_Distance, вбок - если плечо не напротив края предмета.
        /// Глаза - над серединой тела.
        /// </summary>
        private Vector3 GetPath()
        {
            Vector3 body = m_Player.position;
            Vector3 shoulder = body + m_Player.right * (m_Grip.Side == HandSide.Right ? PlayerHandsView.LeanShoulderSide : -PlayerHandsView.LeanShoulderSide);
            Vector3 place = m_Grip.GetPlace(shoulder);
            Vector3 away = Vector3.ProjectOnPlane(m_Grip.transform.up, Vector3.up).normalized;
            float ahead = Mathf.Max(0f, Vector3.Dot(body - place, away) - m_Distance);
            Vector3 aside = Vector3.ProjectOnPlane(Vector3.ProjectOnPlane(place - shoulder, Vector3.up), away);
            return aside - away * ahead;
        }

        private void OnDisable()
        {
            End();
        }

        private void OnDestroy()
        {
            m_Disposables.Dispose();
        }
    }
}