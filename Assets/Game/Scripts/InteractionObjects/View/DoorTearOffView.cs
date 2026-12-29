using DG.Tweening;
using Game.Scripts.Audio.Interfaces;
using Game.Scripts.InteractionObjects.Interfaces;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.InteractionObjects.View
{
    /// <summary>
    /// Выбитая дверь (IBreakableDoor, например InteractionDoor.Break), створка сорвана с петель: она отлетает в сторону
    /// Direction (быстро, потом всё медленнее), опрокидывается через свой нижний край на дальней стороне, как падающая
    /// плита, и ложится плашмя с небольшим отскоком, чуть разворачиваясь. Так же, как на витрине у ключника под клип
    /// Door_Break (EnemyShowcaseDoor, "Срывается с петель"): падение 0.5 с, отлёт 1 м, разворот 9°. В момент выбивания -
    /// IsPlaySound (на него подписан SoundPlayer). Дверь пришла выбитой из сохранения - створка лежит там, куда её
    /// поставил BreakableDoorStateSaver, без полёта и звука.
    /// </summary>
    [JDIMonoController]
    public class DoorTearOffView : MonoBehaviour, ISequence, ISoundPlay
    {
        public Subject<Unit> IsPlaySound => m_IsPlaySound;

        [Tooltip("Выбиваемая дверь (IBreakableDoor: InteractionDoor, BreakableDoor). Пусто - на этом же объекте.")]
        [SerializeField] private MonoBehaviour m_Door;

        [Tooltip("Что отлетает - створка (у HousingDoor - объект Hinge: на нём дверь, коллайдер и модель полотна). " +
                 "Пусто - этот объект.")]
        [SerializeField] private Transform m_Leaf;

        [Tooltip("Куда отлетает створка - направление в осях створки (от того, кто выбивает). Стрелка - в окне Scene.")]
        [SerializeField] private Vector3 m_Direction = Vector3.back;

        [Tooltip("За сколько секунд створка падает на пол.")]
        [SerializeField, Min(0.05f)] private float m_FallDuration = 0.5f;

        [Tooltip("На сколько метров створка отлетает.")]
        [SerializeField, Min(0f)] private float m_Slide = 1f;

        [Tooltip("На сколько градусов створку разворачивает, пока она падает.")]
        [SerializeField] private float m_Yaw = 9f;

        [Tooltip("Отскок от пола: на сколько градусов створка приподнимается после удара и за сколько секунд ложится.")]
        [SerializeField, Min(0f)] private float m_BounceAngle = 4f;

        [SerializeField, Min(0.01f)] private float m_BounceDuration = 0.15f;

        [Tooltip("На сколько градусов створка опрокидывается: 90 - ложится плашмя. Чуть больше - дальний край касается пола, " +
                 "а ближний остаётся приподнятым (мешают ручки или рама), под него кладут обломки.")]
        [SerializeField, Range(80f, 100f)] private float m_RestAngle = 90f;

        [Tooltip("Обломки под ближним краем створки: видны, только пока дверь выбита. Можно не назначать.")]
        [SerializeField] private GameObject m_Debris;

        private readonly CompositeDisposable m_Disposables = new();
        private readonly Subject<Unit> m_IsPlaySound = new();
        private IBreakableDoor m_BreakableDoor;
        private Tween m_Tween;

        // Створка в момент выбивания и то, вокруг чего она падает.
        private Vector3 m_StartPosition;
        private Quaternion m_StartRotation;
        private Vector3 m_Pivot;
        private Vector3 m_Away;
        private Vector3 m_TipAxis;

        private Transform Leaf => m_Leaf != null ? m_Leaf : transform;

        public void MethodInit()
        {
        }

        public void MethodStart()
        {
            m_BreakableDoor = m_Door as IBreakableDoor ?? GetComponent<IBreakableDoor>();

            if (m_BreakableDoor == null)
            {
                Debug.LogWarning($"[{nameof(DoorTearOffView)}] {name}: не найдена выбиваемая дверь (IBreakableDoor).", this);
                return;
            }

            if (m_Debris != null)
            {
                m_BreakableDoor.IsBroken
                    .Subscribe(isBroken => m_Debris.SetActive(isBroken))
                    .AddTo(m_Disposables);
            }

            m_BreakableDoor.IsBroken
                .Skip(1)
                .Where(isBroken => isBroken)
                .Subscribe(_ => OnBroken())
                .AddTo(m_Disposables);
        }

        private void OnBroken()
        {
            // Состояние пришло из сохранения - створка уже лежит на своём месте.
            if (m_BreakableDoor.IsRestoringState)
            {
                return;
            }

            Transform leaf = Leaf;
            m_StartPosition = leaf.position;
            m_StartRotation = leaf.rotation;

            m_Away = leaf.TransformDirection(m_Direction);
            m_Away.y = 0f;
            m_Away = m_Away.sqrMagnitude > 1e-6f ? m_Away.normalized : Vector3.forward;
            m_TipAxis = Vector3.Cross(Vector3.up, m_Away);
            m_Pivot = GetTipPivot(leaf);

            float duration = m_FallDuration + m_BounceDuration;

            m_Tween?.Kill();
            m_Tween = DOVirtual
                .Float(0f, duration, duration, ApplyTear)
                .SetEase(Ease.Linear);
            ApplyTear(0f);

            m_IsPlaySound.OnNext(Unit.Default);
        }

        /// <summary>
        /// Нижний край створки на той стороне, куда она падает: через него она опрокидывается.
        /// </summary>
        private Vector3 GetTipPivot(Transform leaf)
        {
            var renderers = leaf.GetComponentsInChildren<Renderer>();

            if (renderers.Length == 0)
            {
                return leaf.position;
            }

            Bounds bounds = renderers[0].bounds;

            foreach (var leafRenderer in renderers)
            {
                bounds.Encapsulate(leafRenderer.bounds);
            }

            float depth = Mathf.Abs(m_Away.x) * bounds.extents.x + Mathf.Abs(m_Away.z) * bounds.extents.z;
            return new Vector3(bounds.center.x, bounds.min.y, bounds.center.z) + m_Away * depth;
        }

        /// <summary>
        /// Створка через time секунд после выбивания (та же формула, что у витрины, EnemyShowcaseDoor.Tear).
        /// </summary>
        private void ApplyTear(float time)
        {
            float fall = Mathf.Clamp01(time / m_FallDuration);
            float slide = m_Slide * (1f - (1f - fall) * (1f - fall) * (1f - fall));
            float tip = m_RestAngle * fall * fall;

            if (time > m_FallDuration)
            {
                tip = m_RestAngle - m_BounceAngle * Mathf.Sin(Mathf.PI * Mathf.Clamp01((time - m_FallDuration) / m_BounceDuration));
            }

            float yaw = m_Yaw * fall * fall * (3f - 2f * fall);
            Quaternion rotation = Quaternion.AngleAxis(yaw, Vector3.up) * Quaternion.AngleAxis(tip, m_TipAxis);
            Leaf.SetPositionAndRotation(
                m_Pivot + m_Away * slide + rotation * (m_StartPosition - m_Pivot),
                rotation * m_StartRotation);
        }

        private void OnDrawGizmosSelected()
        {
            Transform leaf = Leaf;
            Vector3 away = leaf.TransformDirection(m_Direction);
            away.y = 0f;

            if (away.sqrMagnitude < 1e-6f)
            {
                return;
            }

            Vector3 from = leaf.position + Vector3.up * 0.2f;
            Gizmos.color = new Color(1f, 0.4f, 0.2f);
            Gizmos.DrawLine(from, from + away.normalized * m_Slide);
            Gizmos.DrawWireSphere(from + away.normalized * m_Slide, 0.05f);
        }

        private void OnDestroy()
        {
            m_Tween?.Kill();
            m_Disposables.Dispose();
            m_IsPlaySound.Dispose();
        }
    }
}
