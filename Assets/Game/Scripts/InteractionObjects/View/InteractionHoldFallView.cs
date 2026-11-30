using DG.Tweening;
using Game.Scripts.Audio.Interfaces;
using Game.Scripts.InteractionObjects.Controllers;
using R3;
using UnityEngine;

namespace Game.Scripts.InteractionObjects.View
{
    /// <summary>
    /// Падение предмета, когда действие удержанием (InteractionHold) выполнено: стеллаж заваливается вперёд, от игрока,
    /// с грохотом ударяется об пол (в момент удара - IsPlaySound, на него подписан SoundPlayer) и чуть подскакивает.
    /// Выполнено уже на старте или пришло из сохранения - предмет сразу лежит, без звука. Вращается тот же m_Pivot,
    /// что наклоняет InteractionHoldTiltView; падение начинается с того наклона, до которого его довели.
    /// </summary>
    public class InteractionHoldFallView : MonoBehaviour, ISoundPlay
    {
        public Subject<Unit> IsPlaySound => m_IsPlaySound;

        [SerializeField] private InteractionHold m_Hold;

        [Tooltip("Что падает: точка вращения на нижнем ребре с той стороны, куда предмет падает; сам предмет - " +
                 "её дочерний объект.")]
        [SerializeField] private Transform m_Pivot;

        [Tooltip("Куда предмет падает - направление в осях m_Pivot (0, 0, 1 - вперёд по его оси Z).")]
        [SerializeField] private Vector3 m_Forward = Vector3.forward;

        [Tooltip("На сколько градусов предмет поворачивается, упав (90 - лёг плашмя).")]
        [SerializeField, Range(0f, 120f)] private float m_FallAngle = 90f;

        [Tooltip("Время опрокидывания, с: от начала падения до удара об пол (в момент удара звучит грохот).")]
        [SerializeField, Min(0.05f)] private float m_FallDuration = 0.9f;

        [Tooltip("На сколько градусов предмет подскакивает от удара об пол, если опрокидывается за 1 с. Падает быстрее " +
                 "- подскакивает сильнее, медленнее - слабее (как от скорости удара), но не больше чем в 2.5 раза.")]
        [SerializeField, Min(0f)] private float m_BounceAngle = 4f;

        [Tooltip("Сколько секунд длится подскок после удара.")]
        [SerializeField, Min(0f)] private float m_BounceDuration = 0.3f;

        private readonly CompositeDisposable m_Disposables = new();
        private readonly Subject<Unit> m_IsPlaySound = new();
        private Quaternion m_Rest;
        private Vector3 m_TiltAxis;
        private Sequence m_Sequence;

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
                Debug.LogWarning($"[{nameof(InteractionHoldFallView)}] {name}: не назначены действие или точка вращения.", this);
                return;
            }

            // Выполнено с самого начала - предмет уже лежит.
            if (m_Hold.IsCompleted.CurrentValue)
            {
                SetAngle(m_FallAngle);
            }

            m_Hold.IsCompleted
                .Skip(1)
                .Subscribe(OnCompletedChanged)
                .AddTo(m_Disposables);
        }

        private void OnCompletedChanged(bool isCompleted)
        {
            m_Sequence?.Kill();

            // Состояние пришло из сохранения - предмет просто лежит (или стоит), без падения и звука.
            if (m_Hold.IsRestoringState || !isCompleted)
            {
                SetAngle(isCompleted ? m_FallAngle : 0f);
                return;
            }

            // Подскок - от скорости удара: чем быстрее опрокидывается, тем сильнее.
            float landed = m_FallAngle;
            float bounced = m_FallAngle - m_BounceAngle * Mathf.Min(2.5f, 1f / m_FallDuration);

            m_Sequence = DOTween.Sequence()
                .Append(DOVirtual.Float(CurrentAngle(), landed, m_FallDuration, SetAngle).SetEase(Ease.InQuad))
                .AppendCallback(() => m_IsPlaySound.OnNext(Unit.Default))
                .Append(DOVirtual.Float(landed, bounced, m_BounceDuration * 0.4f, SetAngle).SetEase(Ease.OutQuad))
                .Append(DOVirtual.Float(bounced, landed, m_BounceDuration * 0.6f, SetAngle).SetEase(Ease.InQuad));
        }

        private float CurrentAngle()
        {
            Vector3 up = Quaternion.Inverse(m_Rest) * m_Pivot.localRotation * Vector3.up;
            return Vector3.SignedAngle(Vector3.up, up, m_TiltAxis);
        }

        private void SetAngle(float angle)
        {
            m_Pivot.localRotation = m_Rest * Quaternion.AngleAxis(angle, m_TiltAxis);
        }

        private void OnDestroy()
        {
            m_Sequence?.Kill();
            m_Disposables.Dispose();
            m_IsPlaySound.Dispose();
        }
    }
}
