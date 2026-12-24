using System.Collections.Generic;
using DG.Tweening;
using Game.Scripts.HandsBouquet.Core;
using Game.Scripts.Pickup.View;
using Game.Scripts.Rendering;
using UnityEngine;

namespace Game.Scripts.HandsBouquet.View
{
    /// <summary>
    /// Движение букета из рук и глаз игрока в сцене захвата (порядок сцены - HandsBouquetController).
    ///
    /// В окне осмотра букет подбирается к лицу: из того места, где при осмотре стоят все предметы, - туда, где глаза игрока
    /// из клипа совпадают с камерой.
    ///
    /// Клип Strangle сделан в координатах сцены: начало - пол под игроком, вперёд - от игрока; где глаза игрока,
    /// показывает кость Player Eyes. В первом кадре глаза там, где камера игрока, - с её высотой и наклоном, даже если
    /// он сидел. За Settle Duration уходит наклон, за Fall Duration (пока игрок падает) - остальное: вся сцена встаёт на
    /// своё место на полу, выбранное так, чтобы игрок не упал в стену (HandsBouquetSurroundings). Всё это время букет
    /// держится за глаза точно так же, как в клипе.
    ///
    /// Клип Run - бег на месте, в начале координат: по полу букет везёт этот компонент - туда, куда ведёт HandsBouquetRun.
    /// Начинает он оттуда, где букет стоял в конце Strangle. Тем временем игрок встаёт: его глаза возвращаются к камере.
    /// </summary>
    public class HandsBouquetMotionView : MonoBehaviour
    {
        private const float PathStep = 0.1f;
        private const float MinEyesHeight = 0.15f;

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
        private Renderer[] m_Renderers;
        // Поправка на оси кости глаз: с ней взгляд в первом кадре Strangle - ровно вперёд.
        private Quaternion m_EyesAxes = Quaternion.identity;

        // Копия букета в окне осмотра: как стояла до сближения и где при этом глаза игрока.
        private Transform m_WindowItem;
        private Transform m_WindowEyes;
        private Pose m_WindowPose;
        private float m_WindowScale;
        private Pose m_WindowView;

        private Pose m_Scene;
        // Насколько глаза игрока в начале отличаются от первого кадра клипа.
        private Vector3 m_StartShift;
        private float m_StartTurn;
        private Quaternion m_StartTilt;

        private Vector3 m_RunOffset;

        private Pose m_GetUpFrom;
        private Transform m_PlayerCamera;

        /// <summary>
        /// Есть всё, что нужно для сцены. Нет - при старте в консоли написано, чего не хватает.
        /// </summary>
        public bool IsReady { get; private set; }

        public Transform PlayerEyes => m_PlayerEyes;
        public float StrangleDuration => m_StrangleClip.length;
        public HandsBouquetRunSettings RunSettings => new(m_RunSpeed, m_TurnSpeed, m_LookAhead, m_MinRunDuration, m_MaxRunDuration);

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
        /// Букет в окне осмотра начинает подбираться к лицу: view - где глаза игрока, item - копия букета в окне, eyes - её
        /// кость глаз игрока.
        /// </summary>
        public void BeginApproach(Pose view, Transform item, Transform eyes)
        {
            m_WindowView = view;
            m_WindowItem = item;
            m_WindowEyes = eyes;
            m_WindowPose = new Pose(item.position, item.rotation);
            m_WindowScale = item.localScale.x;
        }

        /// <summary>
        /// progress 0 - букет там, где при осмотре стоят все предметы, 1 - у лица, в настоящем размере: глаза игрока из
        /// клипа совпали с камерой.
        /// </summary>
        public void ShowApproach(float progress)
        {
            float eased = Mathf.SmoothStep(0f, 1f, progress);
            float scale = 1f / transform.lossyScale.x;
            var face = GetRootPose(m_WindowView, GetEyesPose(m_WindowEyes, m_WindowItem), scale);

            m_WindowItem.SetPositionAndRotation(
                Vector3.Lerp(m_WindowPose.position, face.position, eased),
                Quaternion.Slerp(m_WindowPose.rotation, face.rotation, eased));
            m_WindowItem.localScale = Vector3.one * Mathf.Lerp(m_WindowScale, scale, eased);
        }

        /// <summary>
        /// Где глаза игрока и куда они смотрят - в координатах сцены. Глаза - кость модели или её копии, root - корень
        /// букета или копии.
        /// </summary>
        private Pose GetEyesPose(Transform eyes, Transform root)
        {
            return new Pose(ModelToScene * root.InverseTransformPoint(eyes.position),
                ModelToScene * Quaternion.Inverse(root.rotation) * eyes.rotation * m_EyesAxes);
        }

        /// <summary>
        /// Куда поставить корень букета (или копии) с масштабом scale, чтобы глаза игрока из клипа (eyes, в координатах
        /// сцены) оказались в view.
        /// </summary>
        private static Pose GetRootPose(Pose view, Pose eyes, float scale)
        {
            var scene = view.rotation * Quaternion.Inverse(eyes.rotation);
            return new Pose(view.position - scene * (eyes.position * scale), scene * ModelToScene);
        }

        /// <summary>
        /// Начать сцену: глаза игрока сейчас - view. Букет сразу встаёт в первый кадр. playerHeight - высота ног игрока, на
        /// случай если пола под ним не нашлось.
        /// </summary>
        public void Begin(Pose view, float playerHeight, HandsBouquetSurroundings surroundings)
        {
            PrepareModel();
            m_ClipPlayer = new HandsBouquetClipPlayer(m_Animator);
            Eyes = new GameObject($"{name} Eyes").transform;

            if (!surroundings.TryFindFloor(view.position, 3f, out float floor))
            {
                floor = playerHeight;
            }

            var yaw = GetYaw(view.rotation);
            m_Scene = surroundings.FindPlace(new Vector3(view.position.x, floor, view.position.z), yaw, m_EyesPath, m_BodyPath);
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

        /// <summary>
        /// Букет встаёт на руки в первый кадр бега. Возвращает, откуда бежать: точку пола под букетом и поворот сцены.
        /// </summary>
        public Pose BeginRun()
        {
            var body = m_Body.position;
            m_ClipPlayer.Show(m_RunClip, 0f);

            // Кость букета стоит не ровно в начале координат: поворачивается букет вокруг неё.
            m_RunOffset = ModelToScene * transform.InverseTransformPoint(m_Body.position);
            m_RunOffset.y = 0f;
            return new Pose(new Vector3(body.x, m_Scene.position.y, body.z), m_Scene.rotation);
        }

        /// <summary>
        /// Букет бежит: position - точка пола под ним, heading - куда (градусы вокруг вертикали), clipTime - секунды клипа бега.
        /// </summary>
        public void ShowRun(Vector3 position, float heading, float clipTime)
        {
            m_ClipPlayer.Show(m_RunClip, Mathf.Repeat(clipTime, m_RunClip.length));

            var rotation = Quaternion.AngleAxis(heading, Vector3.up);
            transform.SetPositionAndRotation(position - rotation * m_RunOffset, rotation * ModelToScene);
        }

        /// <summary>
        /// Игрок начинает вставать: тело сразу поворачивается туда, куда он смотрел лёжа.
        /// </summary>
        public void BeginGetUp(Transform player, Transform playerCamera)
        {
            m_GetUpFrom = new Pose(Eyes.position, Eyes.rotation);
            m_PlayerCamera = playerCamera;
            player.rotation = Quaternion.Euler(0f, m_GetUpFrom.rotation.eulerAngles.y, 0f);
        }

        /// <summary>
        /// Глаза игрока возвращаются туда, где они у него обычно: к концу (progress 1) его камера там же, и управление
        /// возвращается без скачка.
        /// </summary>
        public void ShowGetUp(float progress)
        {
            float eased = DOVirtual.EasedValue(0f, 1f, progress, Ease.InOutSine);
            Eyes.SetPositionAndRotation(
                Vector3.Lerp(m_GetUpFrom.position, m_PlayerCamera.position, eased),
                Quaternion.Slerp(m_GetUpFrom.rotation, m_PlayerCamera.rotation, eased));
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

        public Bounds GetBounds()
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
