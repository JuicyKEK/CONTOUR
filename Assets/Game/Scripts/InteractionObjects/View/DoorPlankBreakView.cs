using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Game.Scripts.InteractionObjects.Interfaces;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;
using UnityEngine.AI;

namespace Game.Scripts.InteractionObjects.View
{
    /// <summary>
    /// Доска, прибитая поперёк выбиваемой двери (IBreakableDoor, например InteractionDoor.Break), раскалывается, когда дверь
    /// выбивают: целая доска (Plank) пропадает, вместо неё - её куски (Pieces, с Rigidbody) там, где они были в доске. Куски
    /// разлетаются в сторону Direction (от того, кто выбивает) с разбросом и вращением, падают и остаются лежать; в тот же
    /// миг вдоль доски разлетаются щепки (Chips). Куски не толкают игрока, ботов и друг друга (столкновения с ними
    /// выключены); легли (или прошло SettleTime) - замирают без коллайдеров и проходу не мешают.
    /// Дверь пришла выбитой из сохранения - доски нет, куски лежат там, куда их поставил DoorPlankStateSaver, без полёта
    /// и щепок.
    /// </summary>
    [JDIMonoController]
    public class DoorPlankBreakView : MonoBehaviour, ISequence
    {
        // Куски легли, если все спят (но не раньше этого после выбивания).
        private const float MinSettleSeconds = 0.5f;

        [Tooltip("Выбиваемая дверь (IBreakableDoor: InteractionDoor, BreakableDoor). Пусто - ищется в родителях.")]
        [SerializeField] private MonoBehaviour m_Door;

        [Tooltip("Целая доска - пропадает в момент выбивания.")]
        [SerializeField] private GameObject m_Plank;

        [Tooltip("Куски доски (выключены, пока доска цела; Rigidbody - Is Kinematic, без Interpolate). Стоят там, где они " +
                 "были в целой доске.")]
        [SerializeField] private Rigidbody[] m_Pieces;

        [Tooltip("Щепки вдоль доски - играют один раз в момент выбивания.")]
        [SerializeField] private ParticleSystem m_Chips;

        [Tooltip("Куда летят куски - направление в осях этого объекта (от того, кто выбивает). Стрелка - в окне Scene.")]
        [SerializeField] private Vector3 m_Direction = Vector3.forward;

        [Tooltip("Скорость кусков, м/с: от и до (у каждого своя).")]
        [SerializeField] private Vector2 m_Speed = new(2.5f, 3.5f);

        [Tooltip("Разброс направления кусков вбок, градусов (в обе стороны).")]
        [SerializeField, Min(0f)] private float m_Spread = 15f;

        [Tooltip("Скорость кусков вверх в момент выбивания, м/с.")]
        [SerializeField] private float m_Lift = 1f;

        [Tooltip("Вращение кусков, градусов в секунду (у каждого своё, до этого).")]
        [SerializeField, Min(0f)] private float m_Spin = 360f;

        [Tooltip("Через сколько секунд после выбивания куски замирают, даже если ещё не легли.")]
        [SerializeField, Min(0.5f)] private float m_SettleTime = 4f;

        private readonly CompositeDisposable m_Disposables = new();
        private IBreakableDoor m_BreakableDoor;
        private bool m_IsBroken;

        public void MethodInit()
        {
        }

        public void MethodStart()
        {
            m_BreakableDoor = m_Door as IBreakableDoor ?? GetComponentInParent<IBreakableDoor>();

            if (m_BreakableDoor == null)
            {
                Debug.LogWarning($"[{nameof(DoorPlankBreakView)}] {name}: не найдена выбиваемая дверь (IBreakableDoor).", this);
                return;
            }

            // Дверь уже выбита (сохранение применилось раньше) - куски лежат, где их поставил DoorPlankStateSaver.
            if (m_BreakableDoor.IsBroken.CurrentValue)
            {
                ShowBroken(false);
            }

            m_BreakableDoor.IsBroken
                .Skip(1)
                .Where(isBroken => isBroken)
                .Subscribe(_ => ShowBroken(!m_BreakableDoor.IsRestoringState))
                .AddTo(m_Disposables);
        }

        private void ShowBroken(bool isFlying)
        {
            if (m_IsBroken)
            {
                return;
            }

            m_IsBroken = true;

            if (m_Plank != null)
            {
                m_Plank.SetActive(false);
            }

            foreach (var piece in m_Pieces)
            {
                if (piece != null)
                {
                    piece.isKinematic = true;
                    piece.gameObject.SetActive(true);
                }
            }

            IgnoreCollisions();

            if (isFlying)
            {
                Launch();

                if (m_Chips != null)
                {
                    m_Chips.Play(true);
                }
            }

            SettleAsync(isFlying, destroyCancellationToken).Forget();
        }

        private void Launch()
        {
            var away = transform.TransformDirection(m_Direction);
            away.y = 0f;
            away = away.sqrMagnitude > 1e-6f ? away.normalized : transform.forward;

            foreach (var piece in m_Pieces)
            {
                if (piece == null)
                {
                    continue;
                }

                var direction = Quaternion.AngleAxis(Random.Range(-m_Spread, m_Spread), Vector3.up) * away;
                piece.isKinematic = false;
                piece.linearVelocity = direction * Random.Range(m_Speed.x, m_Speed.y) + Vector3.up * m_Lift;
                piece.angularVelocity = Random.onUnitSphere * (Random.Range(0.5f, 1f) * m_Spin * Mathf.Deg2Rad);
            }
        }

        /// <summary>
        /// Куски падают (после загрузки - доходят до пола, если сохранили в полёте), потом замирают без коллайдеров.
        /// </summary>
        private async UniTaskVoid SettleAsync(bool isFlying, CancellationToken token)
        {
            if (!isFlying)
            {
                // Кадр на то, чтобы все сохранённые состояния встали на места (куски - DoorPlankStateSaver).
                await UniTask.NextFrame(token);

                foreach (var piece in m_Pieces)
                {
                    if (piece != null)
                    {
                        piece.isKinematic = false;
                    }
                }
            }

            float time = 0f;

            while (time < m_SettleTime && (time < MinSettleSeconds || !AreAllSleeping()))
            {
                await UniTask.Yield(PlayerLoopTiming.FixedUpdate, token);
                time += Time.fixedDeltaTime;
            }

            foreach (var piece in m_Pieces)
            {
                if (piece == null)
                {
                    continue;
                }

                piece.isKinematic = true;

                foreach (var pieceCollider in piece.GetComponentsInChildren<Collider>())
                {
                    pieceCollider.enabled = false;
                }
            }
        }

        private bool AreAllSleeping()
        {
            foreach (var piece in m_Pieces)
            {
                if (piece != null && !piece.isKinematic && !piece.IsSleeping())
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// Куски не сталкиваются друг с другом (в доске они вплотную), с игроком (CharacterController) и с ботами
        /// (коллайдеры объектов с NavMeshAgent).
        /// </summary>
        private void IgnoreCollisions()
        {
            var pieceColliders = new List<Collider>();

            foreach (var piece in m_Pieces)
            {
                if (piece != null)
                {
                    pieceColliders.AddRange(piece.GetComponentsInChildren<Collider>());
                }
            }

            var walkerColliders = new List<Collider>();
            walkerColliders.AddRange(FindObjectsByType<CharacterController>(FindObjectsInactive.Exclude, FindObjectsSortMode.None));

            foreach (var agent in FindObjectsByType<NavMeshAgent>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                walkerColliders.AddRange(agent.GetComponentsInChildren<Collider>());
            }

            for (int i = 0; i < pieceColliders.Count; i++)
            {
                for (int j = i + 1; j < pieceColliders.Count; j++)
                {
                    Physics.IgnoreCollision(pieceColliders[i], pieceColliders[j]);
                }

                foreach (var walkerCollider in walkerColliders)
                {
                    if (walkerCollider.enabled)
                    {
                        Physics.IgnoreCollision(pieceColliders[i], walkerCollider);
                    }
                }
            }
        }

        private void OnDrawGizmosSelected()
        {
            var away = transform.TransformDirection(m_Direction);
            away.y = 0f;

            if (away.sqrMagnitude < 1e-6f)
            {
                return;
            }

            var from = transform.position + Vector3.up;
            Gizmos.color = new Color(0.6f, 0.4f, 0.2f);
            Gizmos.DrawLine(from, from + away.normalized);
            Gizmos.DrawWireSphere(from + away.normalized, 0.05f);
        }

        private void OnDestroy()
        {
            m_Disposables.Dispose();
        }
    }
}
