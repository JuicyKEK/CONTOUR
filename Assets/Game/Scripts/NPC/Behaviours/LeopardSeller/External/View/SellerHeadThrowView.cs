using Game.Scripts.NPC.Behaviours.LeopardSeller.Controllers;
using Game.Scripts.NPC.Runtime.Controllers;
using Game.Scripts.NPC.Runtime.Data;
using Game.Scripts.Pickup;
using JuicyDI;
using JuicyDI.Attributes;
using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.LeopardSeller.View
{
    /// <summary>
    /// Оторванная голова игрока летит и катится там, где свободно. Путь глаз игрока после броска задан клипом убийства и всегда
    /// один; в кадре броска здесь выбирается поворот этого пути вокруг точки броска (0, 15, 30... градусов в стороны, ближайший к
    /// прямому, где свободна вся длина), а если всё занято - самый свободный, и путь укорачивается до преграды. Высота - из клипа.
    /// Стоит на модели продавщицы, рядом с SellerKillBloodView; числа - в профиле анимаций (Kill Head Throws).
    ///
    /// Работает в LateUpdate после аниматора и до камеры убийства (CinemachineBrain, порядок 100): кость глаз каждый кадр
    /// ставится заново от позы клипа. До броска, в других анимациях и на свободном прямом пути кость не трогается.
    /// </summary>
    [JDIMonoController]
    [DefaultExecutionOrder(-50)]
    public class SellerHeadThrowView : MonoBehaviour, ISequence
    {
        private const float TurnStep = 15f;
        private const float TurnBlendSeconds = 0.15f;
        // Шар у пола приподнят на столько (м), чтобы не задевать сам пол - как коробки места под убийство.
        private const float FloorLift = 0.1f;
        // Столько секунд после поимки ждёт, что аниматор войдёт в анимацию убийства из списка.
        private const float ClipWaitSeconds = 1f;

        private readonly RaycastHit[] m_Hits = new RaycastHit[64];
        private NpcController m_Npc;
        private Animator m_Animator;
        private LeopardSellerBehaviour m_Behaviour;
        private Transform m_Eye;
        private NpcKillHeadThrow m_Throw;
        private bool m_IsWatching;
        private bool m_HasClip;
        private float m_WaitUntil;
        private int m_CheckedHash;
        private int m_StateHash;

        private bool m_IsThrown;
        private float m_ThrowTime;
        private Vector3 m_ThrowPoint;
        private Vector3 m_ClipMove;
        private float m_Turn;
        private float m_Share = 1f;
        private Collider m_Obstacle;
        private Collider m_Nearest;

        // Поза кости из клипа и то, что кость вернула после нашей записи: по нему видно, переписал ли её аниматор (пауза - нет).
        private bool m_HasWritten;
        private Vector3 m_ClipPosition;
        private Quaternion m_ClipRotation;
        private Vector3 m_WrittenPosition;
        private Quaternion m_WrittenRotation;

        /// <summary>Голова брошена, путь выбран (для проверок).</summary>
        public bool IsThrown => m_IsThrown;

        /// <summary>Поворот пути, градусы, вправо - больше нуля (для проверок).</summary>
        public float Turn => m_Turn;

        /// <summary>Какая доля длины пути взята: 1 - вся (для проверок).</summary>
        public float Share => m_Share;

        /// <summary>Преграда, до которой укорочен путь; путь не укорочен - null (для проверок).</summary>
        public Collider Obstacle => m_Obstacle;

        /// <summary>Сдвиг глаза от точки броска в самом клипе, в осях корня бота - в конце должен совпасть с End Offset (для проверок).</summary>
        public Vector2 ClipOffset
        {
            get
            {
                var offset = m_Npc != null ? Quaternion.Inverse(RootYaw()) * m_ClipMove : Vector3.zero;
                return new Vector2(offset.x, offset.z);
            }
        }

        public void MethodInit()
        {
            m_Npc = GetComponentInParent<NpcController>(true);
            m_Animator = GetComponent<Animator>();
            m_Behaviour = GetComponentInParent<LeopardSellerBehaviour>(true);
        }

        public void MethodStart()
        {
            if (m_Npc == null || m_Animator == null)
            {
                Debug.LogWarning($"[NPC] '{name}': SellerHeadThrowView не нашёл бота в родителях или аниматор на своём объекте - путь головы не подгоняется.", this);
                return;
            }

            m_Npc.PlayerKilled += OnPlayerKilled;
        }

        private void OnDisable()
        {
            Stop();
        }

        private void OnDestroy()
        {
            if (m_Npc != null)
            {
                m_Npc.PlayerKilled -= OnPlayerKilled;
            }
        }

        // Анимацию убийства бот включает сразу после события - какая она, видно по аниматору (TryFindThrow).
        private void OnPlayerKilled()
        {
            Stop();

            var profile = Profile;

            if (!isActiveAndEnabled || profile == null || profile.KillHeadThrows.Count == 0)
            {
                return;
            }

            if (m_Eye == null)
            {
                m_Eye = FindChild(m_Animator.transform, profile.KillEyeBone);
            }

            m_IsWatching = m_Eye != null;
            m_WaitUntil = Time.time + ClipWaitSeconds;
        }

        // Убийство кончилось или прервано: кость - как в клипе, если аниматор её сам ещё не переписал.
        private void Stop()
        {
            if (m_HasWritten && m_Eye != null && IsAsWritten())
            {
                m_Eye.SetLocalPositionAndRotation(m_ClipPosition, m_ClipRotation);
            }

            m_IsWatching = false;
            m_HasClip = false;
            m_CheckedHash = 0;
            ResetThrow();
        }

        private void ResetThrow()
        {
            m_HasWritten = false;
            m_IsThrown = false;
            m_ClipMove = Vector3.zero;
            m_Turn = 0f;
            m_Share = 1f;
            m_Obstacle = null;
        }

        private void LateUpdate()
        {
            if (!m_IsWatching)
            {
                return;
            }

            if (m_Eye == null || m_Animator == null || !m_Animator.isActiveAndEnabled)
            {
                Stop();
                return;
            }

            if (!m_HasClip && !TryFindThrow())
            {
                if (Time.time >= m_WaitUntil)
                {
                    Stop();
                }

                return;
            }

            if (!TryGetClipTime(out float clipTime, out float left))
            {
                Stop();
                return;
            }

            if (clipTime < m_Throw.FromSeconds)
            {
                ResetThrow();
                return;
            }

            TakeClipPose();

            if (!m_IsThrown)
            {
                BeginThrow(clipTime);
            }

            PlaceEye(clipTime, left);
        }

        // Аниматор вошёл в анимацию убийства, для которой есть запись. Каждое его состояние сверяется со списком один раз.
        private bool TryFindThrow()
        {
            int hash = m_Animator.IsInTransition(0)
                ? m_Animator.GetNextAnimatorStateInfo(0).shortNameHash
                : m_Animator.GetCurrentAnimatorStateInfo(0).shortNameHash;

            if (hash == m_CheckedHash)
            {
                return false;
            }

            m_CheckedHash = hash;
            m_StateHash = hash;
            var profile = Profile;
            m_HasClip = profile != null && profile.TryGetKillHeadThrow(hash, out m_Throw);
            return m_HasClip;
        }

        /// <summary>
        /// Секунда анимации убийства. left - сколько от неё осталось в позе: 1, а когда аниматор уходит в другую анимацию - до 0
        /// по ходу перехода. false - аниматор из неё ушёл.
        /// </summary>
        private bool TryGetClipTime(out float clipTime, out float left)
        {
            var info = m_Animator.GetCurrentAnimatorStateInfo(0);
            left = 1f;

            if (m_Animator.IsInTransition(0))
            {
                var next = m_Animator.GetNextAnimatorStateInfo(0);

                if (next.shortNameHash == m_StateHash)
                {
                    info = next;
                }
                else
                {
                    left = 1f - Mathf.Clamp01(m_Animator.GetAnimatorTransitionInfo(0).normalizedTime);
                }
            }

            clipTime = info.normalizedTime * info.length;
            return info.shortNameHash == m_StateHash;
        }

        // Поза кости из клипа. Аниматор в этом кадре кость не переписал (пауза) - в ней наша прошлая запись: берётся прежняя поза клипа.
        private void TakeClipPose()
        {
            if (m_HasWritten && IsAsWritten())
            {
                m_Eye.SetLocalPositionAndRotation(m_ClipPosition, m_ClipRotation);
                return;
            }

            m_Eye.GetLocalPositionAndRotation(out m_ClipPosition, out m_ClipRotation);
        }

        private bool IsAsWritten()
        {
            m_Eye.GetLocalPositionAndRotation(out var position, out var rotation);
            return position.Equals(m_WrittenPosition) && rotation.Equals(m_WrittenRotation);
        }

        private void PlaceEye(float clipTime, float left)
        {
            m_Eye.GetPositionAndRotation(out var clipPosition, out var clipRotation);
            m_ClipMove = clipPosition - m_ThrowPoint;
            m_ClipMove.y = 0f;

            // Прямой путь свободен целиком - всё ровно как в клипе.
            if (m_Turn == 0f && m_Share >= 1f)
            {
                return;
            }

            float blend = Mathf.SmoothStep(0f, 1f, (clipTime - m_ThrowTime) / TurnBlendSeconds) * left;
            var turn = Quaternion.AngleAxis(m_Turn * blend, Vector3.up);
            var position = m_ThrowPoint + turn * m_ClipMove * Mathf.Lerp(1f, m_Share, left);
            position.y = clipPosition.y;
            m_Eye.SetPositionAndRotation(position, turn * clipRotation);
            m_Eye.GetLocalPositionAndRotation(out m_WrittenPosition, out m_WrittenRotation);
            m_HasWritten = true;
        }

        // Кадр броска: ближайший к прямому поворот, где свободна вся длина; такого нет - где свободная доля больше.
        private void BeginThrow(float clipTime)
        {
            m_IsThrown = true;
            m_ThrowTime = clipTime;
            m_ThrowPoint = m_Eye.position;

            var offset = new Vector3(m_Throw.EndOffset.x, 0f, m_Throw.EndOffset.y);
            float length = offset.magnitude;

            if (length < 0.01f)
            {
                return;
            }

            var direction = RootYaw() * (offset / length);
            int steps = Mathf.CeilToInt(m_Throw.MaxTurn / TurnStep);
            m_Share = -1f;

            for (int i = 0; i <= steps && m_Share < 1f; i++)
            {
                float angle = Mathf.Min(i * TurnStep, m_Throw.MaxTurn);
                TryTurn(angle, direction, length);

                if (i > 0 && m_Share < 1f)
                {
                    TryTurn(-angle, direction, length);
                }
            }
        }

        private void TryTurn(float angle, Vector3 direction, float length)
        {
            float radius = Mathf.Max(0.01f, m_Throw.Radius);
            var turned = Quaternion.AngleAxis(angle, Vector3.up) * direction;
            var low = m_ThrowPoint;
            low.y = m_Npc.transform.position.y + FloorLift + radius;
            var high = m_ThrowPoint;
            high.y = Mathf.Max(high.y, low.y);

            m_Nearest = null;
            float reach = length + m_Throw.Margin;
            float free = FreeDistance(low, turned, radius, reach);
            free = FreeDistance(high, turned, radius, free);
            float share = free >= reach ? 1f : Mathf.Clamp01((free - m_Throw.Margin) / length);

            if (share > m_Share)
            {
                m_Share = share;
                m_Turn = angle;
                m_Obstacle = m_Nearest;
            }
        }

        // Сколько шар пройдёт от from по direction до преграды (не дальше distance); ближайшая преграда - в m_Nearest.
        private float FreeDistance(Vector3 from, Vector3 direction, float radius, float distance)
        {
            if (distance <= 0f)
            {
                return 0f;
            }

            int count = Physics.SphereCastNonAlloc(from, radius, direction, m_Hits, distance, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);

            // Буфер полон - остальные коллайдеры могли не попасть: считается, что занято (как HasObstacle в NpcShelfHuntState).
            if (count >= m_Hits.Length)
            {
                return 0f;
            }

            for (int i = 0; i < count; i++)
            {
                var collider = m_Hits[i].collider;

                if (IsIgnored(collider))
                {
                    continue;
                }

                float hitDistance = m_Hits[i].distance;

                // Шар касается преграды уже в начале (расстояние 0, стороны не видно): мешает, только если она впереди по лучу.
                if (hitDistance <= 0f)
                {
                    if (!collider.Raycast(new Ray(from, direction), out var ahead, distance + radius))
                    {
                        continue;
                    }

                    hitDistance = Mathf.Max(0f, ahead.distance - radius);
                }

                if (hitDistance < distance)
                {
                    distance = hitDistance;
                    m_Nearest = collider;
                }
            }

            return distance;
        }

        // Не преграда - те же, что в HasObstacle охоты: сам бот, игрок, подбираемый предмет; ещё двойник игрока.
        private bool IsIgnored(Collider collider)
        {
            var other = collider.transform;
            var dummy = m_Behaviour != null ? m_Behaviour.PlayerDummy : null;

            return other.IsChildOf(m_Npc.transform)
                   || (dummy != null && other.IsChildOf(dummy.transform))
                   || other.GetComponentInParent<CharacterController>() != null
                   || other.GetComponentInParent<IPickupObject>() != null;
        }

        private Quaternion RootYaw()
        {
            return Quaternion.Euler(0f, m_Npc.transform.eulerAngles.y, 0f);
        }

        private LeopardSellerAnimationProfileSO Profile
        {
            get
            {
                var appearance = m_Npc.Appearance;
                var profile = appearance != null && appearance.Current?.AnimationProfile != null
                    ? appearance.Current.AnimationProfile
                    : m_Npc.Definition != null ? m_Npc.Definition.AnimationProfile : null;
                return profile as LeopardSellerAnimationProfileSO;
            }
        }

        private static Transform FindChild(Transform root, string childName)
        {
            if (root.name == childName)
            {
                return root;
            }

            for (int i = 0; i < root.childCount; i++)
            {
                var found = FindChild(root.GetChild(i), childName);

                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }
    }
}
