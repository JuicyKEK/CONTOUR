using DG.Tweening;
using Game.Scripts.Audio.Interfaces;
using Game.Scripts.InteractionObjects.Controllers;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.InteractionObjects.View
{
    /// <summary>
    /// Выпить из чашки (InteractionUse): чашка поднимается со стола к лицу игрока (перед камерой, чуть ниже глаз),
    /// наклоняется краем к нему - пьют (в этот момент IsPlaySound: SoundPlayer играет глотки), выпрямляется и к концу
    /// действия возвращается на стол туда же, где стояла. Рук нет - двигается только сама чашка (Item).
    /// </summary>
    [JDIMonoController]
    public class InteractionUseDrinkView : MonoBehaviour, ISequence, ISoundPlay
    {
        public Subject<Unit> IsPlaySound => m_IsPlaySound;

        [Tooltip("Действие с предметом. Пусто - на этом же объекте.")]
        [SerializeField] private InteractionUse m_Use;

        [Tooltip("Что поднимается к лицу - модель чашки (коллайдер и компоненты остаются на столе).")]
        [SerializeField] private Transform m_Item;

        [Tooltip("Где чашка у лица - в осях камеры, м (x - вправо, y - вверх, z - вперёд).")]
        [SerializeField] private Vector3 m_DrinkOffset = new(0f, -0.07f, 0.2f);

        [Tooltip("На сколько градусов чашка наклоняется краем к лицу, когда пьют.")]
        [SerializeField, Range(0f, 120f)] private float m_TiltAngle = 65f;

        [Tooltip("За сколько секунд чашка поднимается к лицу.")]
        [SerializeField, Min(0.01f)] private float m_LiftDuration = 0.6f;

        [Tooltip("За сколько секунд чашка наклоняется (и за столько же выпрямляется).")]
        [SerializeField, Min(0.01f)] private float m_TiltDuration = 0.4f;

        [Tooltip("За сколько секунд до конца действия чашка начинает возвращаться на стол (и за столько же возвращается).")]
        [SerializeField, Min(0.01f)] private float m_ReturnDuration = 0.6f;

        [Tooltip("Как чашка движется (кривая DOTween).")]
        [SerializeField] private Ease m_Ease = Ease.InOutSine;

        private readonly CompositeDisposable m_Disposables = new();
        private readonly Subject<Unit> m_IsPlaySound = new();
        private Sequence m_Sequence;
        private Transform m_Camera;
        private Vector3 m_RestLocalPosition;
        private Quaternion m_RestLocalRotation;
        // От точки модели до середины края - в осях модели (с её масштабом).
        private Vector3 m_RimVector;
        private float m_Lift;
        private float m_Tilt;

        public void MethodInit()
        {
        }

        public void MethodStart()
        {
            if (m_Use == null)
            {
                TryGetComponent(out m_Use);
            }

            if (m_Use == null || m_Item == null)
            {
                Debug.LogWarning($"[{nameof(InteractionUseDrinkView)}] {name}: не назначены действие (InteractionUse) или чашка.", this);
                return;
            }

            m_Item.GetLocalPositionAndRotation(out m_RestLocalPosition, out m_RestLocalRotation);
            m_RimVector = Quaternion.Inverse(m_Item.rotation) * (GetRim() - m_Item.position);

            m_Use.IsUsing
                .Skip(1)
                .Where(isUsing => isUsing)
                .Subscribe(_ => Play())
                .AddTo(m_Disposables);
        }

        private void Play()
        {
            Camera playerCamera = Camera.main;

            if (playerCamera == null)
            {
                return;
            }

            m_Camera = playerCamera.transform;

            // Пьют, пока чашка не вернулась: подъём, наклон - глотки, держат, выпрямляют, возвращают на стол.
            float drink = Mathf.Max(0f, m_Use.Duration - m_LiftDuration - m_TiltDuration * 2f - m_ReturnDuration);

            m_Sequence?.Kill();
            m_Sequence = DOTween.Sequence()
                .Append(DOVirtual.Float(0f, 1f, m_LiftDuration, lift => m_Lift = lift).SetEase(m_Ease))
                .AppendCallback(() => m_IsPlaySound.OnNext(Unit.Default))
                .Append(DOVirtual.Float(0f, 1f, m_TiltDuration, tilt => m_Tilt = tilt).SetEase(m_Ease))
                .AppendInterval(drink)
                .Append(DOVirtual.Float(1f, 0f, m_TiltDuration, tilt => m_Tilt = tilt).SetEase(m_Ease))
                .Append(DOVirtual.Float(1f, 0f, m_ReturnDuration, lift => m_Lift = lift).SetEase(m_Ease))
                .OnUpdate(Apply)
                .OnComplete(PutBack);
            m_Lift = 0f;
            m_Tilt = 0f;
        }

        /// <summary>
        /// Чашка между местом на столе и лицом (камера двигается - чашка за ней) и наклонена краем к лицу. Ведётся за
        /// середину края: он и встаёт в Drink Offset, а наклоняется чашка вокруг него - дно уходит вверх, а не в камеру.
        /// </summary>
        private void Apply()
        {
            if (m_Camera == null)
            {
                PutBack();
                return;
            }

            Transform parent = m_Item.parent;
            Vector3 restPosition = parent != null ? parent.TransformPoint(m_RestLocalPosition) : m_RestLocalPosition;
            Quaternion restRotation = parent != null ? parent.rotation * m_RestLocalRotation : m_RestLocalRotation;

            // У лица чашка стоит прямо и повёрнута к игроку так же, как на столе относительно стола.
            Vector3 forward = m_Camera.forward;
            forward.y = 0f;
            forward = forward.sqrMagnitude > 1e-6f ? forward.normalized : Vector3.forward;
            Quaternion facing = Quaternion.LookRotation(forward, Vector3.up);
            Quaternion drinkRotation = facing * Quaternion.AngleAxis(-m_TiltAngle * m_Tilt, Vector3.right) * m_RestLocalRotation;

            Quaternion rotation = Quaternion.Slerp(restRotation, drinkRotation, m_Lift);
            Vector3 rim = Vector3.Lerp(restPosition + restRotation * m_RimVector, m_Camera.TransformPoint(m_DrinkOffset), m_Lift);
            m_Item.SetPositionAndRotation(rim - rotation * m_RimVector, rotation);
        }

        /// <summary>
        /// Середина края чашки (верх её моделей) в мире.
        /// </summary>
        private Vector3 GetRim()
        {
            var renderers = m_Item.GetComponentsInChildren<Renderer>();

            if (renderers.Length == 0)
            {
                return m_Item.position;
            }

            Bounds bounds = renderers[0].bounds;

            foreach (var itemRenderer in renderers)
            {
                bounds.Encapsulate(itemRenderer.bounds);
            }

            return new Vector3(bounds.center.x, bounds.max.y, bounds.center.z);
        }

        private void PutBack()
        {
            m_Sequence = null;
            m_Lift = 0f;
            m_Tilt = 0f;

            if (m_Item != null)
            {
                m_Item.SetLocalPositionAndRotation(m_RestLocalPosition, m_RestLocalRotation);
            }
        }

        private void OnDestroy()
        {
            m_Sequence?.Kill();
            m_Disposables.Dispose();
            m_IsPlaySound.Dispose();
        }
    }
}
