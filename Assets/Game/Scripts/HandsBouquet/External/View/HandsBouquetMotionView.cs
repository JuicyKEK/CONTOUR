using System.Collections.Generic;
using Game.Scripts.HandsBouquet.Core;
using Game.Scripts.Pickup.View;
using Game.Scripts.Rendering;
using UnityEngine;

namespace Game.Scripts.HandsBouquet.View
{
    /// <summary>
    /// Движение букета из рук и глаз игрока в сцене захвата (порядок сцены - HandsBouquetController).
    ///
    /// Клип Strangle сделан в координатах сцены: начало - пол под игроком, вперёд - от игрока; где глаза игрока,
    /// показывает кость Player Eyes. В первом кадре глаза там, где камера игрока, - с её высотой и наклоном, даже если
    /// он сидел. За Settle Duration уходит наклон, за Fall Duration (пока игрок падает) - остальное: вся сцена встаёт на
    /// своё место на полу, выбранное так, чтобы игрок не упал в стену (HandsBouquetSurroundings). Всё это время букет
    /// держится за глаза точно так же, как в клипе.
    ///
    /// Клип Run - бег на месте, в начале координат: по полу букет везёт этот компонент, обходя препятствия. Начинает он
    /// оттуда, где букет стоял в конце Strangle.
    /// </summary>
    public class HandsBouquetMotionView : MonoBehaviour
    {
        private const float PathStep = 0.1f;
        private const float MinEyesHeight = 0.15f;
        private const float RunStartDuration = 0.25f;
        private const float RunFloorSpeed = 3f;
        private const float RunStopDistance = 0.15f;

        // Модель стоит лицом к игроку (лицо - по её +Z), поэтому "вперёд от игрока" - это её -Z.
        private static readonly Quaternion ModelToScene = Quaternion.Euler(0f, 180f, 0f);

        [Header("Модель")]
        [SerializeField] private Animator m_Animator;
        [Tooltip("Лежачая анимация: на время сцены выключается.")]
        [SerializeField] private PickupAnimationView m_Lying;
        [Tooltip("Кость глаз игрока (PlayerEyes).")]
        [SerializeField] private Transform m_PlayerEyes;
        [Tooltip("Корневая кость (Root): где сам букет.")]
        [SerializeField] private Transform m_Body;

        [Header("Клипы")]
        [Tooltip("Букет душит игрока, отпускает и соскакивает на пол (Strangle).")]
        [SerializeField] private AnimationClip m_StrangleClip;
        [Tooltip("Бег на руках на месте, по кругу (Run).")]
        [SerializeField] private AnimationClip m_RunClip;

        [Header("Начало сцены")]
        [Tooltip("За сколько секунд взгляд игрока выравнивается: в начале он наклонён так, как игрок смотрел.")]
        [SerializeField, Min(0.01f)] private float m_SettleDuration = 0.5f;
        [Tooltip("На какой секунде клипа игрок уже лежит на полу: к ней сцена встаёт на своё место.")]
        [SerializeField, Min(0.01f)] private float m_FallDuration = 1.3f;

        [Header("Побег")]
        [Tooltip("Скорость бега, м/с: с ней кисти в клипе не скользят по полу.")]
        [SerializeField, Min(0f)] private float m_RunSpeed = 3f;
        [Tooltip("Как быстро букет поворачивает, градусов в секунду.")]
        [SerializeField, Min(0f)] private float m_TurnSpeed = 300f;
        [Tooltip("За сколько метров до препятствия букет начинает сворачивать.")]
        [SerializeField, Min(0.1f)] private float m_LookAhead = 1.2f;
        [Tooltip("Сколько секунд букет бежит самое меньшее. Потом исчезает, как только игрок его не видит.")]
        [SerializeField, Min(0f)] private float m_MinRunDuration = 1f;
        [Tooltip("Сколько секунд букет бежит самое большее: потом исчезает, даже если игрок его видит.")]
        [SerializeField, Min(0.1f)] private float m_MaxRunDuration = 8f;

        private readonly List<Vector3> m_EyesPath = new();
        private readonly List<Vector3> m_BodyPath = new();
        private HandsBouquetClipPlayer m_ClipPlayer;
        private HandsBouquetSurroundings m_Surroundings;
        private Renderer[] m_Renderers;
        // Поправка на оси кости глаз: с ней взгляд в первом кадре Strangle - ровно вперёд.
        private Quaternion m_EyesAxes = Quaternion.identity;

        private Pose m_Scene;
        // Насколько глаза игрока в начале отличаются от первого кадра клипа.
        private Vector3 m_StartShift;
        private float m_StartTurn;
        private Quaternion m_StartTilt;

        private float m_RunTime;
        private float m_RunClipTime;
        private Vector3 m_RunOffset;
        private Vector3 m_RunPosition;
        private float m_Heading;
        private float m_TargetHeading;

        /// <summary>
        /// Есть всё, что нужно для сцены. Нет - при старте в консоли написано, чего не хватает.
        /// </summary>
        public bool IsReady { get; private set; }

        public Transform PlayerEyes => m_PlayerEyes;
        public float StrangleDuration => m_StrangleClip.length;

        /// <summary>
        /// Глаза игрока, пока идёт сцена: за ними идёт камера.
        /// </summary>
        public Transform Eyes { get; private set; }

        private void Start()
        {
            if (m_Animator == null || m_Lying == null || m_PlayerEyes == null || m_Body == null || m_StrangleClip == null || m_RunClip == null)
            {
                Debug.LogWarning($"[{nameof(HandsBouquetMotionView)}] {name}: не назначены модель, лежачая анимация, кости (PlayerEyes, " +
                                 "Root) или клипы (Strangle, Run) - сцены захвата не будет, букет осматривается как обычный предмет.", this);
                return;
            }

            m_Renderers = m_Animator.GetComponentsInChildren<Renderer>();
            ReadPaths();
            IsReady = m_Renderers.Length > 0;
        }

        /// <summary>
        /// Поворот корня букета относительно игрока, при котором букет стоит к нему лицом.
        /// </summary>
        public Quaternion FacingRotation => ModelToScene;

        /// <summary>
        /// Где глаза игрока и куда они смотрят - в координатах сцены. Глаза - кость модели или её копии, root - корень
        /// букета или копии.
        /// </summary>
        public Pose GetEyesPose(Transform eyes, Transform root)
        {
            return new Pose(ModelToScene * root.InverseTransformPoint(eyes.position),
                ModelToScene * Quaternion.Inverse(root.rotation) * eyes.rotation * m_EyesAxes);
        }

        /// <summary>
        /// Куда поставить корень букета (или копии) с масштабом scale, чтобы глаза игрока из клипа (eyes, в координатах
        /// сцены) оказались в view.
        /// </summary>
        public static Pose GetRootPose(Pose view, Pose eyes, float scale)
        {
            var scene = view.rotation * Quaternion.Inverse(eyes.rotation);
            return new Pose(view.position - scene * (eyes.position * scale), scene * ModelToScene);
        }

        /// <summary>
        /// Начать сцену: глаза игрока сейчас - view. Букет сразу встаёт в первый кадр.
        /// </summary>
        public void Begin(Pose view, Transform player)
        {
            PrepareModel();
            m_Surroundings = new HandsBouquetSurroundings(player, transform);
            m_ClipPlayer = new HandsBouquetClipPlayer(m_Animator);
            Eyes = new GameObject($"{name} Eyes").transform;

            if (!m_Surroundings.TryFindFloor(view.position, 3f, out float floor))
            {
                floor = player.position.y;
            }

            var yaw = GetYaw(view.rotation);
            m_Scene = m_Surroundings.FindPlace(new Vector3(view.position.x, floor, view.position.z), yaw, m_EyesPath, m_BodyPath);
            m_StartShift = view.position - (m_Scene.position + m_Scene.rotation * m_EyesPath[0]);
            m_StartTurn = Vector3.SignedAngle(m_Scene.rotation * Vector3.forward, yaw * Vector3.forward, Vector3.up);
            m_StartTilt = Quaternion.Inverse(yaw) * view.rotation;

            ShowStrangle(0f);
        }

        public void ShowStrangle(float time)
        {
            m_ClipPlayer.Show(m_StrangleClip, time);

            var eyes = GetEyesPose(m_PlayerEyes, transform);
            float tilt = 1f - Mathf.SmoothStep(0f, 1f, time / m_SettleDuration);
            float shift = 1f - Mathf.SmoothStep(0f, 1f, time / m_FallDuration);

            var position = m_Scene.position + m_Scene.rotation * eyes.position + m_StartShift * shift;
            position.y = Mathf.Max(position.y, m_Scene.position.y + MinEyesHeight);
            var rotation = Quaternion.AngleAxis(m_StartTurn * shift, Vector3.up) * m_Scene.rotation * eyes.rotation *
                           Quaternion.Slerp(Quaternion.identity, m_StartTilt, tilt);

            // Букет - относительно глаз точно как в клипе.
            var root = GetRootPose(new Pose(position, rotation), eyes, 1f);
            transform.SetPositionAndRotation(root.position, root.rotation);
            Eyes.SetPositionAndRotation(position, rotation);
        }

        public void StartRun()
        {
            var body = m_Body.position;
            m_ClipPlayer.Show(m_RunClip, 0f);

            // Кость букета стоит не ровно в начале координат: поворачивается букет вокруг неё.
            m_RunOffset = ModelToScene * transform.InverseTransformPoint(m_Body.position);
            m_RunOffset.y = 0f;
            m_RunPosition = new Vector3(body.x, m_Scene.position.y, body.z);
            m_Heading = m_Scene.rotation.eulerAngles.y;
            m_TargetHeading = m_Surroundings.FindHeading(m_RunPosition, m_Heading, m_LookAhead * 3f);
            m_RunTime = 0f;
            m_RunClipTime = 0f;
            PlaceRun();
        }

        /// <summary>
        /// Бежит дальше. false - убежал: его больше не видно или вышло время.
        /// </summary>
        public bool UpdateRun(float deltaTime)
        {
            m_RunTime += deltaTime;
            float start = Mathf.Clamp01(m_RunTime / RunStartDuration);
            m_RunClipTime += deltaTime * start;
            m_ClipPlayer.Show(m_RunClip, Mathf.Repeat(m_RunClipTime, m_RunClip.length));

            if (m_Surroundings.GetFreeDistance(m_RunPosition, m_TargetHeading, m_LookAhead) < m_LookAhead)
            {
                m_TargetHeading = m_Surroundings.FindHeading(m_RunPosition, m_TargetHeading, m_LookAhead * 2f);
            }

            m_Heading = Mathf.MoveTowardsAngle(m_Heading, m_TargetHeading, m_TurnSpeed * deltaTime);
            var rotation = Quaternion.AngleAxis(m_Heading, Vector3.up);
            float step = m_RunSpeed * start * deltaTime;

            if (m_Surroundings.GetFreeDistance(m_RunPosition, m_Heading, step + RunStopDistance) >= step + RunStopDistance)
            {
                m_RunPosition += rotation * Vector3.forward * step;
            }

            if (m_Surroundings.TryFindFloor(m_RunPosition + Vector3.up * 0.5f, 1f, out float floor))
            {
                m_RunPosition.y = Mathf.MoveTowards(m_RunPosition.y, floor, RunFloorSpeed * deltaTime);
            }

            PlaceRun();

            if (m_RunTime < m_MinRunDuration)
            {
                return true;
            }

            var playerCamera = Camera.main;
            return m_RunTime < m_MaxRunDuration && playerCamera != null && m_Surroundings.IsSeen(playerCamera, GetBounds());
        }

        private void PlaceRun()
        {
            var rotation = Quaternion.AngleAxis(m_Heading, Vector3.up);
            transform.SetPositionAndRotation(m_RunPosition - rotation * m_RunOffset, rotation * ModelToScene);
        }

        public void Hide()
        {
            m_Animator.gameObject.SetActive(false);
        }

        /// <summary>
        /// Сцена кончилась или её прервали.
        /// </summary>
        public void End()
        {
            m_ClipPlayer?.Dispose();
            m_ClipPlayer = null;

            if (Eyes != null)
            {
                Destroy(Eyes.gameObject);
            }
        }

        private Bounds GetBounds()
        {
            var bounds = m_Renderers[0].bounds;

            foreach (var part in m_Renderers)
            {
                bounds.Encapsulate(part.bounds);
            }

            return bounds;
        }

        private static Quaternion GetYaw(Quaternion view)
        {
            var forward = Vector3.ProjectOnPlane(view * Vector3.forward, Vector3.up);

            // Игрок смотрит прямо под ноги.
            if (forward.sqrMagnitude < 0.0001f)
            {
                forward = Vector3.ProjectOnPlane(view * Vector3.up, Vector3.up);
            }

            return Quaternion.LookRotation(forward.normalized, Vector3.up);
        }

        /// <summary>
        /// Запоминает по клипу Strangle, где в сцене бывают глаза игрока и сам букет.
        /// </summary>
        private void ReadPaths()
        {
            var cullingMode = m_Animator.cullingMode;
            m_Animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            using (var clipPlayer = new HandsBouquetClipPlayer(m_Animator))
            {
                clipPlayer.Show(m_StrangleClip, 0f);
                m_EyesAxes = Quaternion.Inverse(ModelToScene * Quaternion.Inverse(transform.rotation) * m_PlayerEyes.rotation);

                for (float time = 0f; time < m_StrangleClip.length + PathStep; time += PathStep)
                {
                    clipPlayer.Show(m_StrangleClip, Mathf.Min(time, m_StrangleClip.length));
                    m_EyesPath.Add(ModelToScene * transform.InverseTransformPoint(m_PlayerEyes.position));
                    m_BodyPath.Add(ModelToScene * transform.InverseTransformPoint(m_Body.position));
                }
            }

            m_Animator.cullingMode = cullingMode;
            m_Lying.RestPose?.Apply();
        }

        /// <summary>
        /// Букет больше не предмет: ничему не мешает, не подсвечен, анимируется и вне экрана, стоит в сцене сам по себе.
        /// </summary>
        private void PrepareModel()
        {
            m_Lying.enabled = false;
            m_Animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            foreach (var bouquetCollider in GetComponentsInChildren<Collider>())
            {
                bouquetCollider.enabled = false;
            }

            foreach (var skinned in GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                skinned.updateWhenOffscreen = true;
            }

            if (TryGetComponent(out PickupHighlight highlight))
            {
                highlight.enabled = false;
            }

            transform.SetParent(null, true);
            transform.localScale = Vector3.one;
        }

        private void OnDestroy()
        {
            End();
        }
    }
}
