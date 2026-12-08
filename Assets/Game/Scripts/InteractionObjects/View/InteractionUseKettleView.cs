using DG.Tweening;
using Game.Scripts.InteractionObjects.Controllers;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.InteractionObjects.View
{
    /// <summary>
    /// Полить цветок из чайника (InteractionUse + InteractionUsePourView): рук нет - чайник сам поднимается со своего
    /// места, переезжает к горшку и наклоняется так, что кончик носика (Spout Tip) оказывается ровно в начале струи,
    /// носиком вниз, - как раз к тому моменту, когда струя начинает литься (Delay струи). Пока льётся, чайник так и
    /// стоит. Когда струя перестала литься (за StopBeforeEnd до конца действия), он выпрямляется и возвращается точно на
    /// своё место (положение и поворот - как до полива). Струю и звук ведут свои виды, чайник их не трогает.
    /// </summary>
    [JDIMonoController]
    public class InteractionUseKettleView : MonoBehaviour, ISequence
    {
        [Tooltip("Действие с предметом. Пусто - на этом же объекте.")]
        [SerializeField] private InteractionUse m_Use;

        [Tooltip("Струя: по ней берутся время (Delay, StopBeforeEnd) и точка начала струи. Пусто - на этом же объекте.")]
        [SerializeField] private InteractionUsePourView m_Pour;

        [Tooltip("Чайник - модель, которая двигается (коллайдеров у неё нет - игрока не толкает).")]
        [SerializeField] private Transform m_Kettle;

        [Tooltip("Кончик носика - дочерняя точка чайника: она встаёт в начало струи.")]
        [SerializeField] private Transform m_SpoutTip;

        [Tooltip("На сколько градусов чайник наклоняется носиком вниз, когда льёт.")]
        [SerializeField, Range(0f, 120f)] private float m_TiltAngle = 55f;

        [Tooltip("Куда смотрит носик, когда льёт: поворот (градусы, вокруг вертикали) от направления 'от места чайника к " +
                 "горшку'. Больше 0 - по часовой стрелке, если смотреть сверху.")]
        [SerializeField, Range(-180f, 180f)] private float m_TurnAngle = 15f;

        [Tooltip("За сколько секунд чайник от своего места доходит до горшка (кончает к началу струи). Не дольше Delay струи.")]
        [SerializeField, Min(0.05f)] private float m_MoveDuration = 0.8f;

        [Tooltip("За сколько секунд чайник после конца струи возвращается на своё место.")]
        [SerializeField, Min(0.05f)] private float m_ReturnDuration = 0.5f;

        [Tooltip("На сколько метров чайник по пути к горшку и обратно поднимается выше прямой линии (в середине пути; у " +
                 "места и у горшка - 0). Чтобы не задеть листья цветка.")]
        [SerializeField, Min(0f)] private float m_ArcHeight = 0.05f;

        [Tooltip("Как чайник движется (кривая DOTween).")]
        [SerializeField] private Ease m_Ease = Ease.InOutSine;

        private readonly CompositeDisposable m_Disposables = new();
        private Sequence m_Sequence;
        private Vector3 m_RestLocalPosition;
        private Quaternion m_RestLocalRotation;
        // От точки чайника до кончика носика - в осях чайника (с его масштабом).
        private Vector3 m_TipVector;
        private float m_Blend;

        public void MethodInit()
        {
        }

        public void MethodStart()
        {
            if (m_Use == null)
            {
                TryGetComponent(out m_Use);
            }

            if (m_Pour == null)
            {
                TryGetComponent(out m_Pour);
            }

            if (m_Use == null || m_Pour == null || m_Kettle == null || m_SpoutTip == null)
            {
                Debug.LogWarning($"[{nameof(InteractionUseKettleView)}] {name}: не назначены действие (InteractionUse), струя " +
                                 "(InteractionUsePourView), чайник или кончик его носика.", this);
                return;
            }

            m_Kettle.GetLocalPositionAndRotation(out m_RestLocalPosition, out m_RestLocalRotation);
            m_TipVector = Quaternion.Inverse(m_Kettle.rotation) * (m_SpoutTip.position - m_Kettle.position);

            m_Use.IsUsing
                .Skip(1)
                .Where(isUsing => isUsing)
                .Subscribe(_ => Play())
                .AddTo(m_Disposables);
        }

        private void Play()
        {
            // Подносит к горшку так, чтобы прийти к началу струи; держит, пока льётся; после струи - на место.
            float move = Mathf.Min(m_MoveDuration, m_Pour.Delay);
            float pour = Mathf.Max(0f, m_Use.Duration - m_Pour.Delay - m_Pour.StopBeforeEnd);

            m_Sequence?.Kill();
            m_Blend = 0f;
            m_Sequence = DOTween.Sequence()
                .AppendInterval(m_Pour.Delay - move)
                .Append(DOVirtual.Float(0f, 1f, move, blend => m_Blend = blend).SetEase(m_Ease))
                .AppendInterval(pour)
                .Append(DOVirtual.Float(1f, 0f, m_ReturnDuration, blend => m_Blend = blend).SetEase(m_Ease))
                .OnUpdate(Apply)
                .OnKill(PutBack);
        }

        /// <summary>
        /// Чайник между своим местом и позой над горшком: положение и поворот - по одной и той же доле пути; в середине
        /// пути чайник на Arc Height выше прямой линии.
        /// </summary>
        private void Apply()
        {
            GetRestPose(out Vector3 restPosition, out Quaternion restRotation);
            GetPourPose(restPosition, restRotation, out Vector3 pourPosition, out Quaternion pourRotation);
            Vector3 arc = Vector3.up * (m_ArcHeight * Mathf.Sin(Mathf.PI * m_Blend));
            m_Kettle.SetPositionAndRotation(Vector3.Lerp(restPosition, pourPosition, m_Blend) + arc,
                Quaternion.Slerp(restRotation, pourRotation, m_Blend));
        }

        private void GetRestPose(out Vector3 position, out Quaternion rotation)
        {
            Transform parent = m_Kettle.parent;
            position = parent != null ? parent.TransformPoint(m_RestLocalPosition) : m_RestLocalPosition;
            rotation = parent != null ? parent.rotation * m_RestLocalRotation : m_RestLocalRotation;
        }

        /// <summary>
        /// Поза, в которой льёт: носик повёрнут от места чайника к горшку (плюс Turn Angle), чайник наклонён носиком вниз
        /// на Tilt Angle, кончик носика - ровно в начале струи.
        /// </summary>
        private void GetPourPose(Vector3 restPosition, Quaternion restRotation, out Vector3 position, out Quaternion rotation)
        {
            Vector3 origin = m_Pour.PourOrigin;
            Vector3 spout = Flat(restRotation * m_TipVector);
            Vector3 facing = Quaternion.AngleAxis(m_TurnAngle, Vector3.up) * Flat(origin - restPosition);
            Quaternion turn = Quaternion.FromToRotation(spout, facing);
            Quaternion tilt = Quaternion.AngleAxis(m_TiltAngle, Vector3.Cross(Vector3.up, facing));
            rotation = tilt * turn * restRotation;
            position = origin - rotation * m_TipVector;
        }

        private static Vector3 Flat(Vector3 vector)
        {
            vector.y = 0f;
            return vector.sqrMagnitude > 1e-8f ? vector.normalized : Vector3.forward;
        }

        private void PutBack()
        {
            m_Sequence = null;
            m_Blend = 0f;

            if (m_Kettle != null)
            {
                m_Kettle.SetLocalPositionAndRotation(m_RestLocalPosition, m_RestLocalRotation);
            }
        }

        private void OnDestroy()
        {
            m_Sequence?.Kill();
            m_Disposables.Dispose();
        }
    }
}
