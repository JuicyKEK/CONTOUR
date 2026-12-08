using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using JuicyDI;
using JuicyDI.Attributes;
using UnityEngine;
using UnityEngine.AI;

namespace Game.Scripts.NPC.Runtime.Controllers
{
    /// <summary>
    /// Предмет в руке бота только на время одной анимации (мимик кухни пьёт чай - чашка Cup01 у него в руке, как на витрине
    /// противников). Пока аниматор не в этой анимации, предмет стоит на своём месте (на столе - где его поставили в сцене).
    /// Аниматор переходит в анимацию - когда рука дошла до предмета (место предмета в кости ближе Attach Distance к месту на
    /// столе), предмет переходит в кость и двигается с рукой. Аниматор переходит из анимации:
    ///  - рука уже у стола (место предмета в кости ближе Release Distance к месту на столе) - предмет снова на своём месте;
    ///  - в состояние "сидит за столом" (Seated States - обычный конец анимации) - предмет остаётся в руке, пока рука снова
    ///    не у стола, тогда он на своём месте (как и раньше);
    ///  - в состояние "сначала поставить" (Put Down States: тянется захлопнуть дверь) - предмет сразу на своём месте;
    ///  - в любое другое (вскочил) - предмет остаётся в руке, пока рука над столом (Surface), и падает из руки (физика,
    ///    Prop Body), когда рука вышла за край стола дальше Drop Margin, - на пол; остаётся лежать, в руку больше не берётся
    ///    (после загрузки сохранения он снова на столе - так стоит в сцене). Пока он ещё в руке, бот снова сел (анимация или
    ///    Seated States) или тянется к двери (Put Down States) - предмет на своём месте. Prop Body не задан - остаётся в
    ///    руке, как раньше; стол не задан - падает сразу.
    /// На столе и в руке коллайдеры предмета выключены - игрока он не толкает. Падающий предмет игрока и ботов не толкает
    /// (столкновения с ними выключены) и не выталкивается из коллайдеров, в которых уже был в момент падения, кроме пола
    /// (из него поднимается); лёг (или прошло Settle Time) - замирает без коллайдеров.
    /// </summary>
    [JDIMonoController]
    public class NpcHandPropView : MonoBehaviour, ISequence, IUpdateSequence
    {
        // Предмет лёг, если спит (но не раньше этого после падения).
        private const float MinSettleSeconds = 0.5f;
        // В момент падения предмет в коллайдере, который выталкивает его вверх (направление не круче 45° от вертикали), - это
        // пол под ним.
        private const float FloorPushUp = 0.7f;

        [Tooltip("Аниматор модели бота.")]
        [SerializeField] private Animator m_Animator;

        [Tooltip("Состояние аниматора (слой 0), пока оно идёт - предмет в руке (например 'Drink_Tea').")]
        [SerializeField] private string m_State = "Drink_Tea";

        [Tooltip("Предмет (например чашка Cup01). Его место в сцене - место на столе.")]
        [SerializeField] private Transform m_Prop;

        [Tooltip("Кость, в которой предмет, пока идёт анимация (например Fingers.L).")]
        [SerializeField] private Transform m_Bone;

        [Tooltip("Где предмет в кости - в её осях (м), как на витрине противников.")]
        [SerializeField] private Vector3 m_HoldPosition;

        [Tooltip("Поворот предмета в кости - в её осях (градусы), как на витрине противников.")]
        [SerializeField] private Vector3 m_HoldRotation;

        [Tooltip("Предмет переходит в руку, когда его место в кости ближе этого (м) к месту на столе: рука дошла до него.")]
        [SerializeField, Min(0.001f)] private float m_AttachDistance = 0.01f;

        [Tooltip("После анимации предмет возвращается на стол, когда его место в кости ближе этого (м) к месту на столе: " +
                 "рука снова у стола. В обычном конце анимации рука должна быть ближе этого.")]
        [SerializeField, Min(0.001f)] private float m_ReleaseDistance = 0.05f;

        [Tooltip("Состояния аниматора 'сидит за столом' (например 'Eat_Soup'): аниматор ушёл в них из анимации - обычный " +
                 "конец, предмет встаёт на место, когда рука снова у стола.")]
        [SerializeField] private string[] m_SeatedStates = { "Eat_Soup" };

        [Tooltip("Состояния аниматора, перед которыми предмет из руки сразу встаёт на место (например 'Door_Slam_Reach' - " +
                 "бот тянется захлопнуть дверь).")]
        [SerializeField] private string[] m_PutDownStates = { "Door_Slam_Reach" };

        [Tooltip("Rigidbody предмета (Is Kinematic, коллайдеры предмета выключены). Аниматор ушёл из анимации в другое " +
                 "состояние (бот вскочил) - предмет падает из руки и остаётся лежать. Пусто - остаётся в руке, пока рука " +
                 "не у стола.")]
        [SerializeField] private Rigidbody m_PropBody;

        [Tooltip("Стол, над которым предмет (его коллайдер). Бот вскочил с предметом в руке - предмет падает, когда рука вышла " +
                 "за край стола (по горизонтали дальше Drop Margin), - на пол. Пусто - падает сразу, как вскочил.")]
        [SerializeField] private Collider m_Surface;

        [Tooltip("Насколько (м) предмет в руке должен выйти за край стола по горизонтали, чтобы падать, не задевая стол.")]
        [SerializeField, Min(0f)] private float m_DropMargin = 0.15f;

        [Tooltip("Через сколько секунд после падения предмет замирает, даже если ещё не лёг.")]
        [SerializeField, Min(0.5f)] private float m_SettleTime = 4f;

        private Transform m_RestParent;
        private Vector3 m_RestLocalPosition;
        private Quaternion m_RestLocalRotation;
        private Vector3 m_RestLocalScale;
        private int m_StateHash;
        private int[] m_SeatedHashes;
        private int[] m_PutDownHashes;
        private bool m_IsHeld;
        private bool m_IsJumpedUp;
        private bool m_IsDropped;
        private Vector3 m_PrevPropPosition;
        private float m_PrevDeltaTime;
        private Vector3 m_HandVelocity;

        public void MethodInit()
        {
        }

        public void MethodStart()
        {
            if (m_Animator == null || m_Prop == null || m_Bone == null || string.IsNullOrEmpty(m_State))
            {
                Debug.LogWarning($"[{nameof(NpcHandPropView)}] {name}: не назначены аниматор, состояние, предмет или кость.", this);
                enabled = false;
                return;
            }

            m_RestParent = m_Prop.parent;
            m_Prop.GetLocalPositionAndRotation(out m_RestLocalPosition, out m_RestLocalRotation);
            m_RestLocalScale = m_Prop.localScale;
            m_StateHash = Animator.StringToHash(m_State);
            m_SeatedHashes = ToHashes(m_SeatedStates);
            m_PutDownHashes = ToHashes(m_PutDownStates);

            if (m_PropBody != null)
            {
                m_PropBody.isKinematic = true;
                SetPropColliders(false);
            }
        }

        public void CustomUpdate()
        {
            if (!enabled || m_Prop == null || m_IsDropped || !TryGetState(out int state))
            {
                return;
            }

            bool isInState = state == m_StateHash;

            if (!m_IsHeld)
            {
                if (isInState && HandToRestDistance() <= m_AttachDistance)
                {
                    Hold();
                }

                return;
            }

            // Аниматор двигает руку после CustomUpdate: сдвиг с прошлого кадра рука сделала за время прошлого кадра.
            var position = m_Prop.position;
            m_HandVelocity = m_PrevDeltaTime > 0f ? (position - m_PrevPropPosition) / m_PrevDeltaTime : Vector3.zero;
            m_PrevPropPosition = position;
            m_PrevDeltaTime = Time.deltaTime;

            if (m_IsJumpedUp)
            {
                TickJumpedUp(state);
                return;
            }

            if (isInState)
            {
                return;
            }

            // Анимация кончилась, и рука снова у стола; или бот сначала ставит предмет (тянется к двери).
            if (HandToRestDistance() <= m_ReleaseDistance || Contains(m_PutDownHashes, state))
            {
                PutBack();
                return;
            }

            // Вскочил с предметом в руке - предмет падает, когда рука уже не над столом.
            if (m_PropBody != null && !Contains(m_SeatedHashes, state))
            {
                m_IsJumpedUp = true;
                TickJumpedUp(state);
            }
        }

        /// <summary>
        /// Бот вскочил с предметом в руке: рука вышла за край стола - предмет падает; снова сел или тянется к двери - предмет
        /// на своём месте.
        /// </summary>
        private void TickJumpedUp(int state)
        {
            if (state == m_StateHash || Contains(m_SeatedHashes, state) || Contains(m_PutDownHashes, state))
            {
                PutBack();
                return;
            }

            if (!IsOverSurface())
            {
                Drop();
            }
        }

        /// <summary>
        /// Предмет над столом: по горизонтали ближе Drop Margin к столу. Стол не задан - не над столом.
        /// </summary>
        private bool IsOverSurface()
        {
            if (m_Surface == null || !m_Surface.enabled || !m_Surface.gameObject.activeInHierarchy)
            {
                return false;
            }

            // Ближайшая точка стола к предмету, перенесённому на высоту середины стола, - по горизонтали.
            var position = m_Prop.position;
            position.y = m_Surface.bounds.center.y;
            var offset = m_Surface.ClosestPoint(position) - position;
            offset.y = 0f;
            return offset.sqrMagnitude < m_DropMargin * m_DropMargin;
        }

        /// <summary>
        /// Состояние аниматора сейчас или то, в которое он переходит (в переходе важно, куда он идёт: из анимации - уже не в
        /// ней). false - аниматор выключен.
        /// </summary>
        private bool TryGetState(out int state)
        {
            state = 0;

            if (m_Animator == null || !m_Animator.isActiveAndEnabled || m_Animator.runtimeAnimatorController == null)
            {
                return false;
            }

            var info = m_Animator.IsInTransition(0) ? m_Animator.GetNextAnimatorStateInfo(0) : m_Animator.GetCurrentAnimatorStateInfo(0);
            state = info.shortNameHash;
            return true;
        }

        /// <summary>
        /// Расстояние от места предмета в кости до его места на столе (0 - рука у предмета).
        /// </summary>
        private float HandToRestDistance()
        {
            Vector3 rest = m_RestParent != null ? m_RestParent.TransformPoint(m_RestLocalPosition) : m_RestLocalPosition;
            return Vector3.Distance(m_Bone.TransformPoint(m_HoldPosition), rest);
        }

        private void Hold()
        {
            m_IsHeld = true;
            // Масштаб в мире - как на столе.
            m_Prop.SetParent(m_Bone, true);
            m_Prop.SetLocalPositionAndRotation(m_HoldPosition, Quaternion.Euler(m_HoldRotation));
            m_PrevPropPosition = m_Prop.position;
            m_PrevDeltaTime = Time.deltaTime;
            m_HandVelocity = Vector3.zero;
        }

        private void PutBack()
        {
            m_IsHeld = false;
            m_IsJumpedUp = false;
            m_Prop.SetParent(m_RestParent, false);
            m_Prop.SetLocalPositionAndRotation(m_RestLocalPosition, m_RestLocalRotation);
            m_Prop.localScale = m_RestLocalScale;
        }

        /// <summary>
        /// Предмет падает из руки там, где рука сейчас, со скоростью руки.
        /// </summary>
        private void Drop()
        {
            m_IsHeld = false;
            m_IsJumpedUp = false;
            m_IsDropped = true;
            m_Prop.SetParent(m_RestParent, true);
            m_Prop.localScale = m_RestLocalScale;
            SetPropColliders(true);
            IgnoreWalkers();
            IgnoreOverlaps();
            m_PropBody.isKinematic = false;
            m_PropBody.linearVelocity = m_HandVelocity;
            m_PropBody.angularVelocity = Vector3.zero;
            SettleAsync(destroyCancellationToken).Forget();
        }

        /// <summary>
        /// Предмет лёг (спит, но не раньше MinSettleSeconds) или прошло Settle Time - замирает без коллайдеров.
        /// </summary>
        private async UniTaskVoid SettleAsync(CancellationToken token)
        {
            float time = 0f;

            while (time < m_SettleTime && (time < MinSettleSeconds || !m_PropBody.IsSleeping()))
            {
                await UniTask.Yield(PlayerLoopTiming.FixedUpdate, token);
                time += Time.fixedDeltaTime;
            }

            m_PropBody.isKinematic = true;
            SetPropColliders(false);
        }

        /// <summary>
        /// Падающий предмет не сталкивается с игроком (CharacterController) и ботами (коллайдеры объектов с NavMeshAgent).
        /// </summary>
        private void IgnoreWalkers()
        {
            var walkerColliders = new List<Collider>();
            walkerColliders.AddRange(FindObjectsByType<CharacterController>(FindObjectsInactive.Exclude, FindObjectsSortMode.None));

            foreach (var agent in FindObjectsByType<NavMeshAgent>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                walkerColliders.AddRange(agent.GetComponentsInChildren<Collider>());
            }

            foreach (var propCollider in m_PropBody.GetComponentsInChildren<Collider>())
            {
                foreach (var walkerCollider in walkerColliders)
                {
                    if (walkerCollider.enabled)
                    {
                        Physics.IgnoreCollision(propCollider, walkerCollider);
                    }
                }
            }
        }

        /// <summary>
        /// Предмет не выталкивается из коллайдеров, в которых он уже был в момент падения (рука ушла в стол, невидимая стена
        /// у пролома): столкновения с ними выключены - он падает дальше. Из пола (выталкивает вверх - рука с предметом у
        /// пола) предмет поднимается над ним, а не проваливается сквозь него.
        /// </summary>
        private void IgnoreOverlaps()
        {
            foreach (var propCollider in m_PropBody.GetComponentsInChildren<Collider>())
            {
                var bounds = propCollider.bounds;
                var propTransform = propCollider.transform;

                foreach (var other in Physics.OverlapBox(bounds.center, bounds.extents, Quaternion.identity, Physics.AllLayers,
                             QueryTriggerInteraction.Ignore))
                {
                    if (other == propCollider || other.attachedRigidbody == m_PropBody)
                    {
                        continue;
                    }

                    var otherTransform = other.transform;

                    if (!Physics.ComputePenetration(propCollider, propTransform.position, propTransform.rotation, other,
                            otherTransform.position, otherTransform.rotation, out var direction, out float distance))
                    {
                        continue;
                    }

                    if (direction.y >= FloorPushUp)
                    {
                        m_Prop.position += direction * distance;
                        continue;
                    }

                    Physics.IgnoreCollision(propCollider, other);
                }
            }
        }

        private void SetPropColliders(bool isEnabled)
        {
            foreach (var propCollider in m_PropBody.GetComponentsInChildren<Collider>(true))
            {
                propCollider.enabled = isEnabled;
            }
        }

        private static int[] ToHashes(string[] states)
        {
            if (states == null)
            {
                return new int[0];
            }

            var hashes = new int[states.Length];

            for (int i = 0; i < states.Length; i++)
            {
                hashes[i] = Animator.StringToHash(states[i]);
            }

            return hashes;
        }

        private static bool Contains(int[] hashes, int hash)
        {
            foreach (int h in hashes)
            {
                if (h == hash)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
