using Game.Scripts.Audio.Interfaces;
using Game.Scripts.InteractionObjects.Controllers;
using R3;
using UnityEngine;

namespace Game.Scripts.InteractionObjects.View
{
    /// <summary>
    /// Выбитая дверь (BreakableDoor): полотно вылетает из проёма - его Rigidbody из кинематического становится обычным,
    /// получает скорость в сторону m_Direction, опрокидывается верхом вперёд и дальше падает само; в этот момент -
    /// IsPlaySound (на него подписан SoundPlayer). Пока дверь не выбита, полотно кинематическое и стоит в проёме.
    /// Дверь пришла выбитой из сохранения - полотно лежит там, куда его поставил BreakableDoorStateSaver, неподвижно
    /// и без звука.
    /// </summary>
    public class BreakableDoorView : MonoBehaviour, ISoundPlay
    {
        public Subject<Unit> IsPlaySound => m_IsPlaySound;

        [Tooltip("Выбиваемая дверь. Пусто - на этом же объекте.")]
        [SerializeField] private BreakableDoor m_Door;

        [Tooltip("Rigidbody полотна. Пусто - на этом же объекте.")]
        [SerializeField] private Rigidbody m_Body;

        [Tooltip("Куда полотно вылетает - направление в осях полотна (из комнаты на площадку). Немного вверх - " +
                 "вылетает выше.")]
        [SerializeField] private Vector3 m_Direction = Vector3.forward;

        [Tooltip("Скорость, с которой полотно вылетает, м/с.")]
        [SerializeField, Min(0f)] private float m_Speed = 3f;

        [Tooltip("Как быстро полотно в полёте опрокидывается верхом вперёд, рад/с.")]
        [SerializeField, Min(0f)] private float m_Spin = 2f;

        [Tooltip("Добавка к вращению в случайную сторону, рад/с: полотно вылетает каждый раз немного по-своему.")]
        [SerializeField, Min(0f)] private float m_SpinRandom = 0.5f;

        private readonly CompositeDisposable m_Disposables = new();
        private readonly Subject<Unit> m_IsPlaySound = new();

        private void Start()
        {
            if (m_Door == null)
            {
                TryGetComponent(out m_Door);
            }

            if (m_Body == null)
            {
                TryGetComponent(out m_Body);
            }

            if (m_Door == null || m_Body == null)
            {
                Debug.LogWarning($"[{nameof(BreakableDoorView)}] {name}: не назначены дверь или Rigidbody полотна.", this);
                return;
            }

            // И целое полотно в проёме, и выбитое из сохранения стоят неподвижно.
            m_Body.isKinematic = true;

            m_Door.IsBroken
                .Skip(1)
                .Where(isBroken => isBroken)
                .Subscribe(_ => OnBroken())
                .AddTo(m_Disposables);
        }

        private void OnBroken()
        {
            // Состояние пришло из сохранения - полотно уже лежит на своём месте.
            if (m_Door.IsRestoringState)
            {
                m_Body.isKinematic = true;
                return;
            }

            Vector3 direction = m_Body.transform.TransformDirection(m_Direction).normalized;
            Vector3 toppleAxis = Vector3.Cross(Vector3.up, direction).normalized;

            m_Body.isKinematic = false;
            m_Body.interpolation = RigidbodyInterpolation.Interpolate;
            m_Body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            m_Body.linearVelocity = direction * m_Speed;
            m_Body.angularVelocity = toppleAxis * m_Spin + Random.insideUnitSphere * m_SpinRandom;

            m_IsPlaySound.OnNext(Unit.Default);
        }

        private void OnDestroy()
        {
            m_Disposables.Dispose();
            m_IsPlaySound.Dispose();
        }
    }
}
