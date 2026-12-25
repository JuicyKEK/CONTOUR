using System;
using UnityEngine;

namespace Game.TestScenes.EnemyShowcase
{
    /// <summary>
    /// Сцена просмотра противников: держит на Animator этого объекта одно состояние контроллера.
    /// Зацикленные анимации (Idle, Walk, Run, Grope) играют непрерывно; разовые (Hit, Scream) запускаются заново
    /// каждые m_Repeat секунд. Для ходьбы и бега параметр Speed ставится в скорость клипа, а флаг с именем
    /// состояния (Grope) включается - иначе контроллер сам вернул бы монстра в стойку.
    /// </summary>
    [RequireComponent(typeof(Animator))]
    public class EnemyShowcaseClip : MonoBehaviour
    {
        private static readonly int SpeedId = UnityEngine.Animator.StringToHash("Speed");

        [Tooltip("Имя состояния в контроллере анимации (Idle, Walk, Run, Hit, Scream, Idle_Sit, Grope).")]
        [SerializeField] private string m_State = "Idle";

        [Tooltip("Через сколько секунд запускать состояние заново (для разовых анимаций). 0 - не перезапускать.")]
        [SerializeField] private float m_Repeat;

        [Tooltip("Значение параметра Speed, пока играет это состояние (м/с). Для ходьбы и бега - скорость, при которой ноги не скользят.")]
        [SerializeField] private float m_Speed;

        [Tooltip("Необязательный участник парной анимации. Имя состояния совпадает у обоих контроллеров.")]
        [SerializeField] private Animator m_Player;
        [SerializeField] private GameObject m_Pickup;
        [SerializeField] private float m_PickupTime;
        [SerializeField] private Bounds m_Frame;
        [SerializeField] private Bounds[] m_MovingFrame;

        private Animator m_Animator;
        private float m_Next;
        private bool m_IsReturned; // ряд выключали: аниматор сброшен, в ближайшем обновлении состояние запускается заново

        /// <summary>Состояние контроллера, которое держит этот объект.</summary>
        public string State => m_State;

        /// <summary>Скорость ходьбы или бега в этом состоянии (м/с), 0 - стоит.</summary>
        public float Speed => m_Speed;

        public Animator Animator => m_Animator != null ? m_Animator : (m_Animator = GetComponent<Animator>());

        /// <summary>Аниматор участника парной анимации (манекен или руки игрока) или null.</summary>
        public Animator Player => m_Player;

        /// <summary>Предмет, который появляется с секунды PickupTime (ключ в руке), или null.</summary>
        public GameObject Pickup => m_Pickup;

        /// <summary>Состояние запущено с начала (старт сцены, повтор через m_Repeat, R, выбор ряда): всё, что ряд добавляет
        /// к анимации (кровь, куски, экран, ключ в пальцах), начинается заново.</summary>
        public event Action Replayed;

        /// <summary>Секунда состояния m_State (идёт переход в него - секунда следующего состояния). false - аниматор не в нём.</summary>
        public bool TryGetTime(out float time)
        {
            var animator = Animator;
            var info = animator.GetCurrentAnimatorStateInfo(0);

            if (!info.IsName(m_State) && animator.IsInTransition(0))
            {
                info = animator.GetNextAnimatorStateInfo(0);
            }

            bool isInState = info.IsName(m_State);
            time = isInState ? info.normalizedTime * info.length : 0f;
            return isInState;
        }

        // Для движущихся пар границы измерены вдоль клипа. У старых рядов их даёт сама модель.
        public Bounds Frame(float progress)
        {
            if (m_MovingFrame == null || m_MovingFrame.Length < 2)
            {
                return m_Frame;
            }

            float index = Mathf.Clamp01(progress) * (m_MovingFrame.Length - 1);
            int i = Mathf.Min(Mathf.FloorToInt(index), m_MovingFrame.Length - 2);
            var a = m_MovingFrame[i];
            var b = m_MovingFrame[i + 1];
            return new Bounds(Vector3.Lerp(a.center, b.center, index - i), Vector3.Lerp(a.size, b.size, index - i));
        }

        /// <summary>Запустить состояние заново с начала (и отсчёт до следующего повтора).</summary>
        public void Replay()
        {
            if (m_Animator == null)
            {
                m_Animator = GetComponent<Animator>();
            }

            Play();
        }

        private void OnEnable()
        {
            m_IsReturned = m_Animator != null;
        }

        private void Start()
        {
            m_Animator = GetComponent<Animator>();
            // Букет Безликого спрятан в FBX масштабом кости 0, поэтому его импортированные границы нулевые и камера его отсекает:
            // рендерерам ряда с границами нулевого размера границы считаем по позе каждый кадр.
            foreach (var skinned in GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (skinned.localBounds.size == Vector3.zero)
                {
                    skinned.updateWhenOffscreen = true;
                }
            }

            Play();
        }

        private void Update()
        {
            if (m_IsReturned || (m_Repeat > 0f && Time.time >= m_Next))
            {
                Play();
            }
        }

        private void LateUpdate()
        {
            if (m_Pickup == null)
            {
                return;
            }

            var state = m_Animator.GetCurrentAnimatorStateInfo(0);
            bool visible = state.IsName(m_State) && state.normalizedTime * state.length >= m_PickupTime;
            if (m_Pickup.activeSelf != visible)
            {
                m_Pickup.SetActive(visible);
            }
        }

        private void Play()
        {
            foreach (var parameter in m_Animator.parameters)
            {
                if (parameter.nameHash == SpeedId)
                {
                    m_Animator.SetFloat(SpeedId, m_Speed);
                }

                // флаг с именем состояния (например Grope у сидящего рабочего) держит контроллер в этом состоянии
                if (parameter.type == AnimatorControllerParameterType.Bool && parameter.name == m_State)
                {
                    m_Animator.SetBool(parameter.nameHash, true);
                }
            }

            m_Animator.Play(m_State, 0, 0f);
            if (m_Player != null)
            {
                m_Player.Play(m_State, 0, 0f);
            }

            m_IsReturned = false;
            m_Next = Time.time + m_Repeat;
            Replayed?.Invoke();
        }
    }
}
