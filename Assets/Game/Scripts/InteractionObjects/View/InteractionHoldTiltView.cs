using DG.Tweening;
using Game.Scripts.InteractionObjects.Controllers;
using R3;
using UnityEngine;

namespace Game.Scripts.InteractionObjects.View
{
    /// <summary>
    /// Наклон тяжёлого предмета, который валят удержанием E (InteractionHold): чем больше сделано, тем сильнее он плавно
    /// кренится вперёд, от игрока. Отпустили E, не доделав, - плавно возвращается в положение по прогрессу (прогресс
    /// сбросили - встаёт ровно). Вращается m_Pivot - точка на нижнем ребре с той стороны, куда предмет падает. Когда
    /// действие выполнено, наклоном больше не управляет - предмет роняет InteractionHoldFallView.
    /// </summary>
    public class InteractionHoldTiltView : MonoBehaviour
    {
        [SerializeField] private InteractionHold m_Hold;

        [Tooltip("Что наклоняется: точка вращения на нижнем ребре с той стороны, куда предмет падает; сам предмет - " +
                 "её дочерний объект.")]
        [SerializeField] private Transform m_Pivot;

        [Tooltip("Куда предмет кренится - направление в осях m_Pivot (0, 0, 1 - вперёд по его оси Z).")]
        [SerializeField] private Vector3 m_Forward = Vector3.forward;

        [Tooltip("Наклон, когда действие почти выполнено, градусы.")]
        [SerializeField, Range(0f, 45f)] private float m_MaxTilt = 12f;

        [Tooltip("Наклон от прогресса: по горизонтали прогресс 0..1, по вертикали доля m_MaxTilt. Тяжёлый предмет " +
                 "сначала едва поддаётся.")]
        [SerializeField] private AnimationCurve m_TiltByProgress = new(new Keyframe(0f, 0f, 0f, 0f), new Keyframe(1f, 1f, 2f, 2f));

        [Tooltip("Плавность, пока толкают: примерно за столько секунд наклон догоняет прогресс. Больше - мягче, " +
                 "но с запаздыванием; 0 - без сглаживания.")]
        [SerializeField, Min(0f)] private float m_FollowTime = 0.3f;

        [Tooltip("За сколько секунд предмет возвращается, когда E отпустили.")]
        [SerializeField, Min(0f)] private float m_SettleDuration = 0.8f;

        [Tooltip("Как предмет возвращается, когда E отпустили (кривая DOTween).")]
        [SerializeField] private Ease m_SettleEase = Ease.InOutSine;

        private readonly CompositeDisposable m_Disposables = new();
        private Quaternion m_Rest;
        private Vector3 m_TiltAxis;
        private float m_Angle;
        private float m_AngleVelocity;
        private Tween m_Tween;

        private void Awake()
        {
            if (m_Pivot == null)
            {
                return;
            }

            m_Rest = m_Pivot.localRotation;
            var forward = m_Forward.sqrMagnitude > 0f ? m_Forward.normalized : Vector3.forward;
            m_TiltAxis = Vector3.Cross(Vector3.up, forward).normalized;
        }

        private void Start()
        {
            if (m_Hold == null || m_Pivot == null)
            {
                Debug.LogWarning($"[{nameof(InteractionHoldTiltView)}] {name}: не назначены действие или точка вращения.", this);
                return;
            }

            // Положение на старте - сразу: действие могло быть выполнено с самого начала (тогда предмет кладёт
            // InteractionHoldFallView).
            if (!m_Hold.IsCompleted.CurrentValue)
            {
                SetAngle(TargetAngle(m_Hold.HoldProgress.CurrentValue));
            }

            m_Hold.HoldProgress
                .Skip(1)
                .Subscribe(OnProgressChanged)
                .AddTo(m_Disposables);

            m_Hold.IsHolding
                .Skip(1)
                .Where(isHolding => !isHolding)
                .Subscribe(_ => Settle())
                .AddTo(m_Disposables);

            m_Hold.IsCompleted
                .Skip(1)
                .Subscribe(OnCompletedChanged)
                .AddTo(m_Disposables);
        }

        private void OnCompletedChanged(bool isCompleted)
        {
            m_Tween?.Kill();
            m_AngleVelocity = 0f;

            // Снова не выполнено (сохранение вернуло предмет на место) - наклон по прогрессу, сразу.
            if (!isCompleted)
            {
                SetAngle(TargetAngle(m_Hold.HoldProgress.CurrentValue));
            }
        }

        private void OnProgressChanged(float progress)
        {
            if (m_Hold.IsCompleted.CurrentValue)
            {
                return;
            }

            // Состояние пришло из сохранения - предмет просто стоит в нужном положении.
            if (m_Hold.IsRestoringState)
            {
                m_Tween?.Kill();
                m_AngleVelocity = 0f;
                SetAngle(TargetAngle(progress));
                return;
            }

            // Пока толкают, прогресс меняется каждый кадр - наклон плавно его догоняет.
            if (m_Hold.IsHolding.CurrentValue)
            {
                m_Tween?.Kill();
                SetAngle(Mathf.SmoothDamp(m_Angle, TargetAngle(progress), ref m_AngleVelocity, m_FollowTime));
                return;
            }

            // Прогресс сбросили, когда E отпустили.
            Settle();
        }

        private void Settle()
        {
            if (m_Hold.IsCompleted.CurrentValue || m_Hold.HoldProgress.CurrentValue >= 1f)
            {
                return;
            }

            m_Tween?.Kill();
            m_AngleVelocity = 0f;
            m_Tween = DOTween
                .To(() => m_Angle, SetAngle, TargetAngle(m_Hold.HoldProgress.CurrentValue), m_SettleDuration)
                .SetEase(m_SettleEase);
        }

        private float TargetAngle(float progress)
        {
            return m_MaxTilt * m_TiltByProgress.Evaluate(progress);
        }

        private void SetAngle(float angle)
        {
            m_Angle = angle;
            m_Pivot.localRotation = m_Rest * Quaternion.AngleAxis(angle, m_TiltAxis);
        }

        private void OnDestroy()
        {
            m_Tween?.Kill();
            m_Disposables.Dispose();
        }
    }
}
