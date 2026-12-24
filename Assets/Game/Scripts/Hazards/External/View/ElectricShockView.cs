using DG.Tweening;
using Game.Scripts.Audio.Interfaces;
using Game.Scripts.Hazards.External.Controllers;
using Game.Scripts.Player.Runtime.Interfaces;
using Game.Scripts.ShaderPrewarm.Runtime.Interfaces;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Game.Scripts.Hazards.External.View
{
    /// <summary>
    /// Смерть от удара током от первого лица (<see cref="ElectricHazardController.IsShocking"/>). Пока игрока бьёт током:
    /// - от ближайшего провода к игроку бьёт дуга разряда;
    /// - по краям кадра снизу вверх ползут ломаные разряды (тело игрока под током), сыплются искры, рядом мигает
    ///   голубой свет, экран вспыхивает и мерцает белым;
    /// - камеру трясёт (судороги), в конце она падает и заваливается набок - игрок падает. Дальше экран темнеет (это
    ///   уже контроллер: возврат к сохранению).
    /// Разряды, искры и свет - объект Effect: на время удара он встаёт на камеру игрока. Камера двигается только
    /// смещением поверх обычного взгляда (IPlayerCameraOffset). Звук удара - SoundPlayer на этом же объекте (ISoundPlay).
    /// Разряды и искры встают в очередь камеры прогрева (<see cref="IShaderPrewarmService"/>): их шейдеры собираются
    /// заранее, а не в момент удара.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(132)]
    public class ElectricShockView : MonoBehaviour, ISequence, IShaderPrewarmSource, ISoundPlay
    {
        [Inject] private IPlayerCameraOffset m_CameraOffset;
        // В сцене без ядра игры прогрева нет.
        [Inject(IsOptional = true)] private IShaderPrewarmService m_ShaderPrewarm;

        [SerializeField] private ElectricHazardController m_Hazard;

        [Header("Разряды у глаз")]
        [Tooltip("Разряды, искры и свет: на время удара встаёт на камеру игрока (выключен, пока удара нет).")]
        [SerializeField] private Transform m_Effect;

        [Tooltip("Ломаные разряды по краям кадра (LineRenderer в координатах Effect).")]
        [SerializeField] private LineRenderer[] m_Arcs;

        [Tooltip("На каком расстоянии от глаз идут разряды, м (больше ближней плоскости камеры).")]
        [SerializeField, Min(0.06f)] private float m_ArcDistance = 0.3f;

        [Tooltip("Длина разряда от края кадра, в долях половины высоты кадра (от и до).")]
        [SerializeField] private Vector2 m_ArcLength = new(0.25f, 0.7f);

        [Tooltip("Насколько разряд отходит от прямой, в долях его длины.")]
        [SerializeField, Range(0f, 0.5f)] private float m_ArcJitter = 0.2f;

        [Tooltip("Как часто разряды меняют форму, раз в секунду.")]
        [SerializeField, Min(1f)] private float m_FlickerRate = 28f;

        [Tooltip("Искры у глаз.")]
        [SerializeField] private ParticleSystem m_Sparks;

        [Tooltip("Голубой свет разряда рядом с игроком. Без теней.")]
        [SerializeField] private Light m_Light;

        [Tooltip("Яркость света разряда.")]
        [SerializeField, Min(0f)] private float m_LightIntensity = 6f;

        [Header("Дуга от провода")]
        [Tooltip("Дуга от провода к игроку (LineRenderer в мировых координатах).")]
        [SerializeField] private LineRenderer m_Strike;

        [Tooltip("Откуда бьёт дуга: ближайшая к игроку точка (концы проводов).")]
        [SerializeField] private Transform[] m_StrikeOrigins;

        [Tooltip("Сколько секунд бьёт дуга от провода.")]
        [SerializeField, Min(0f)] private float m_StrikeDuration = 0.6f;

        [Header("Вспышка")]
        [Tooltip("Цвет вспышки во весь экран (поверх интерфейса, под затемнением смерти).")]
        [SerializeField] private Color m_FlashColor = new(0.8f, 0.9f, 1f, 1f);

        [Tooltip("Яркость первой вспышки.")]
        [SerializeField, Range(0f, 1f)] private float m_FlashPeak = 0.85f;

        [Tooltip("За сколько секунд гаснет первая вспышка.")]
        [SerializeField, Min(0.01f)] private float m_FlashDuration = 0.2f;

        [Tooltip("Яркость мерцания экрана, пока бьёт током.")]
        [SerializeField, Range(0f, 1f)] private float m_FlashFlicker = 0.3f;

        [Header("Камера")]
        [Tooltip("Судороги: насколько камера дёргается, градусы (наклон, поворот, крен).")]
        [SerializeField] private Vector3 m_ShakeRotation = new(3f, 3f, 5f);

        [Tooltip("Судороги: насколько камера дёргается, м.")]
        [SerializeField, Min(0f)] private float m_ShakePosition = 0.02f;

        [Tooltip("Падение: куда поворачивается камера к концу, градусы (вниз, вбок, на плечо).")]
        [SerializeField] private Vector3 m_FallRotation = new(30f, 12f, 65f);

        [Tooltip("Падение: куда сдвигается камера к концу, м (в её осях: y - вверх).")]
        [SerializeField] private Vector3 m_FallPosition = new(0f, -1.15f, 0.15f);

        [Tooltip("Какая доля удара током - падение (в конце).")]
        [SerializeField, Range(0.05f, 0.9f)] private float m_FallShare = 0.35f;

        private static readonly Vector3[] s_Points = new Vector3[16];

        private readonly CompositeDisposable m_Disposables = new();
        private readonly Subject<Unit> m_IsPlaySound = new();
        private Transform m_EffectParent;
        private Transform m_Camera;
        private Transform m_StrikeOrigin;
        private Vector3 m_Shake;
        private Vector3 m_ShakeOffset;
        private float m_Progress;
        private float m_Time;
        private float m_NextFlicker;
        private float m_FlickerFlash;
        private CanvasGroup m_Flash;
        private Mesh m_PrewarmMesh;
        private Tween m_Tween;

        public Subject<Unit> IsPlaySound => m_IsPlaySound;

        public string PrewarmLabel => "удар током";

        public bool IsPrewarmReady => this != null && m_Hazard != null && !m_Hazard.IsShocking.CurrentValue
                                      && m_Arcs != null && m_Arcs.Length > 0 && m_Arcs[0] != null;

        public void MethodInit()
        {
            if (m_Effect != null)
            {
                m_EffectParent = m_Effect.parent;
                m_Effect.gameObject.SetActive(false);
            }

            if (m_Strike != null)
            {
                m_Strike.gameObject.SetActive(false);
            }
        }

        public void MethodStart()
        {
            if (m_Hazard == null)
            {
                Debug.LogWarning($"[{nameof(ElectricShockView)}] {name}: не назначены провода под током (ElectricHazardController).", this);
                return;
            }

            m_Hazard.IsShocking
                .Where(isShocking => isShocking)
                .Subscribe(_ => Play())
                .AddTo(m_Disposables);

            m_ShaderPrewarm?.Enqueue(this);
        }

        private void Play()
        {
            var mainCamera = Camera.main;

            if (mainCamera == null)
            {
                Debug.LogWarning($"[{nameof(ElectricShockView)}] {name}: нет камеры игрока (Camera.main) - удар током без анимации.", this);
                return;
            }

            m_Camera = mainCamera.transform;
            m_StrikeOrigin = FindStrikeOrigin(m_Camera.position);

            if (m_Effect != null)
            {
                m_Effect.SetParent(m_Camera, false);
                m_Effect.localPosition = Vector3.zero;
                m_Effect.localRotation = Quaternion.identity;
                m_Effect.gameObject.SetActive(true);
            }

            EnsureFlash();

            if (m_Strike != null)
            {
                m_Strike.gameObject.SetActive(m_StrikeOrigin != null);
            }

            m_Time = 0f;
            m_NextFlicker = 0f;
            m_IsPlaySound.OnNext(Unit.Default);

            m_Tween?.Kill();
            m_Progress = 0f;
            m_Tween = DOTween.To(() => m_Progress, SetProgress, 1f, m_Hazard.ShockDuration)
                .SetEase(Ease.Linear)
                .OnComplete(OnShockEnded);
        }

        /// <summary>
        /// progress 0..1: судороги, потом падение (последняя доля m_FallShare). Разряды и свет слабеют к концу падения.
        /// </summary>
        private void SetProgress(float progress)
        {
            m_Progress = progress;
            m_Time += Time.deltaTime;

            float fall = Mathf.InverseLerp(1f - m_FallShare, 1f, progress);
            float power = 1f - Mathf.Clamp01(fall / 0.7f);
            bool isFlicker = m_Time >= m_NextFlicker;

            if (isFlicker)
            {
                m_NextFlicker = m_Time + 1f / m_FlickerRate;
                Flicker(power);
            }

            float fallShape = fall * fall;
            var rotation = m_Shake * power + m_FallRotation * fallShape;
            var position = m_ShakeOffset * power + m_FallPosition * fallShape;
            SetCameraOffset(rotation, position);

            if (m_Flash != null)
            {
                float firstFlash = m_FlashPeak * (1f - Mathf.Clamp01(m_Time / m_FlashDuration));
                m_Flash.alpha = Mathf.Max(firstFlash, m_FlickerFlash * power);
            }

            if (m_Light != null)
            {
                m_Light.enabled = power > 0.01f && m_Light.intensity > 0.01f;
            }
        }

        /// <summary>
        /// Новый кадр разряда: судорога камеры, форма разрядов, искры, свет, мерцание экрана.
        /// </summary>
        private void Flicker(float power)
        {
            m_Shake = new Vector3(
                Random.Range(-1f, 1f) * m_ShakeRotation.x,
                Random.Range(-1f, 1f) * m_ShakeRotation.y,
                Random.Range(-1f, 1f) * m_ShakeRotation.z);
            m_ShakeOffset = Random.insideUnitSphere * m_ShakePosition;
            m_FlickerFlash = Random.value < 0.3f ? Random.Range(0.3f, 1f) * m_FlashFlicker : 0f;

            if (m_Light != null)
            {
                m_Light.intensity = m_LightIntensity * power * (Random.value < 0.35f ? 0.15f : Random.Range(0.6f, 1f));
            }

            if (m_Sparks != null && Random.value < 0.5f * power)
            {
                m_Sparks.Emit(Random.Range(3, 9));
            }

            UpdateArcs(power);
            UpdateStrike();
        }

        /// <summary>
        /// Разряды по краям кадра: заходят в кадр от нижнего края (тело) или от боковых и гаснут, не доходя до середины.
        /// </summary>
        private void UpdateArcs(float power)
        {
            if (m_Arcs == null)
            {
                return;
            }

            var mainCamera = Camera.main;
            float halfHeight = m_ArcDistance * Mathf.Tan((mainCamera != null ? mainCamera.fieldOfView : 60f) * 0.5f * Mathf.Deg2Rad);
            float halfWidth = halfHeight * (mainCamera != null ? mainCamera.aspect : 16f / 9f);

            foreach (var arc in m_Arcs)
            {
                if (arc == null)
                {
                    continue;
                }

                bool isOn = Random.value < 0.25f + 0.7f * power;
                arc.enabled = isOn;

                if (!isOn)
                {
                    continue;
                }

                float side = Random.value < 0.5f ? -1f : 1f;
                bool isFromSide = Random.value < 0.5f;
                var start = isFromSide
                    ? new Vector3(side * 1.05f * halfWidth, Random.Range(-1f, 0.6f) * halfHeight, m_ArcDistance)
                    : new Vector3(Random.Range(-0.95f, 0.95f) * halfWidth, -1.05f * halfHeight, m_ArcDistance);
                // Сбоку - к середине и немного вверх, снизу - вверх и вбок.
                var inward = isFromSide
                    ? new Vector3(-side, Random.Range(-0.2f, 0.8f), 0f)
                    : new Vector3(Random.Range(-0.6f, 0.6f), 1f, 0f);
                var end = start + inward.normalized * (Random.Range(m_ArcLength.x, m_ArcLength.y) * halfHeight);

                int count = BuildBolt(start, end, Mathf.Min(arc.positionCount > 1 ? arc.positionCount : 12, s_Points.Length));
                arc.positionCount = count;
                arc.SetPositions(s_Points);
                arc.widthMultiplier = Random.Range(0.6f, 1.2f) * power;
            }
        }

        /// <summary>
        /// Дуга от ближайшего провода к груди игрока - первые m_StrikeDuration секунд.
        /// </summary>
        private void UpdateStrike()
        {
            if (m_Strike == null || m_StrikeOrigin == null || m_Camera == null)
            {
                return;
            }

            bool isOn = m_Time < m_StrikeDuration;
            m_Strike.gameObject.SetActive(isOn);

            if (!isOn)
            {
                return;
            }

            var chest = m_Camera.position - Vector3.up * 0.45f + m_Camera.forward * 0.2f;
            int count = BuildBolt(m_StrikeOrigin.position, chest, s_Points.Length);
            m_Strike.positionCount = count;
            m_Strike.SetPositions(s_Points);
            m_Strike.widthMultiplier = Random.Range(0.7f, 1.3f);
        }

        /// <summary>
        /// Ломаная молния от start до end в s_Points: концы на месте, середина отходит от прямой сильнее всего.
        /// </summary>
        private int BuildBolt(Vector3 start, Vector3 end, int count)
        {
            count = Mathf.Clamp(count, 2, s_Points.Length);
            var direction = end - start;
            float length = direction.magnitude;
            var side = Vector3.Cross(direction, Vector3.forward);

            if (side.sqrMagnitude < 0.0001f)
            {
                side = Vector3.Cross(direction, Vector3.up);
            }

            side.Normalize();
            var up = Vector3.Cross(direction, side).normalized;

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)(count - 1);
                float spread = Mathf.Sin(t * Mathf.PI) * m_ArcJitter * length;
                s_Points[i] = start + direction * t + side * (Random.Range(-1f, 1f) * spread) + up * (Random.Range(-0.5f, 0.5f) * spread);
            }

            return count;
        }

        private Transform FindStrikeOrigin(Vector3 position)
        {
            Transform nearest = null;
            float nearestDistance = float.MaxValue;

            if (m_StrikeOrigins == null)
            {
                return null;
            }

            foreach (var origin in m_StrikeOrigins)
            {
                if (origin == null)
                {
                    continue;
                }

                float distance = (origin.position - position).sqrMagnitude;

                if (distance < nearestDistance)
                {
                    nearestDistance = distance;
                    nearest = origin;
                }
            }

            return nearest;
        }

        private void OnShockEnded()
        {
            m_Tween = null;

            // Камера остаётся на полу - дальше экран темнеет и игра возвращается к сохранению.
            foreach (var arc in m_Arcs)
            {
                if (arc != null)
                {
                    arc.enabled = false;
                }
            }

            if (m_Light != null)
            {
                m_Light.enabled = false;
            }

            if (m_Strike != null)
            {
                m_Strike.gameObject.SetActive(false);
            }

            if (m_Flash != null)
            {
                m_Flash.alpha = 0f;
            }
        }

        /// <summary>
        /// Слой вспышки во весь экран - создаётся при первом ударе в сцене этого объекта и уходит вместе с ней. Под
        /// затемнением смерти (NpcScreenFade - самый верхний слой).
        /// </summary>
        private void EnsureFlash()
        {
            if (m_Flash != null)
            {
                return;
            }

            var root = new GameObject("ElectricShockFlash", typeof(Canvas), typeof(CanvasGroup));

            if (gameObject.scene.IsValid() && gameObject.scene.isLoaded)
            {
                SceneManager.MoveGameObjectToScene(root, gameObject.scene);
            }

            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = short.MaxValue - 2;

            m_Flash = root.GetComponent<CanvasGroup>();
            m_Flash.alpha = 0f;
            m_Flash.blocksRaycasts = false;
            m_Flash.interactable = false;

            var image = new GameObject("Flash", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            image.transform.SetParent(root.transform, false);
            image.rectTransform.anchorMin = Vector2.zero;
            image.rectTransform.anchorMax = Vector2.one;
            image.rectTransform.offsetMin = Vector2.zero;
            image.rectTransform.offsetMax = Vector2.zero;
            image.color = m_FlashColor;
            image.raycastTarget = false;
        }

        private void SetCameraOffset(Vector3 rotation, Vector3 position)
        {
            // Камеры игрока может не быть (сцена без игрока) или её уже выгрузили.
            if (m_CameraOffset == null || m_CameraOffset is Object cameraObject && cameraObject == null)
            {
                return;
            }

            m_CameraOffset.RotationOffset = rotation;
            m_CameraOffset.PositionOffset = position;
        }

        public bool TryGetPrewarmBounds(out Bounds bounds)
        {
            bounds = new Bounds(transform.position, Vector3.one);
            return true;
        }

        /// <summary>
        /// Разряд (материал разрядов на маленьком меше) и искры - камере прогрева.
        /// </summary>
        public void Prewarm(IShaderPrewarmContext context)
        {
            if (m_PrewarmMesh == null)
            {
                m_PrewarmMesh = new Mesh { name = "ElectricShockPrewarm" };
                m_PrewarmMesh.SetVertices(new[] { new Vector3(-0.1f, -0.1f, 0f), new Vector3(0.1f, -0.1f, 0f), new Vector3(-0.1f, 0.1f, 0f), new Vector3(0.1f, 0.1f, 0f) });
                m_PrewarmMesh.SetUVs(0, new[] { Vector2.zero, Vector2.right, Vector2.up, Vector2.one });
                m_PrewarmMesh.SetColors(new[] { Color.white, Color.white, Color.white, Color.white });
                m_PrewarmMesh.SetTriangles(new[] { 0, 2, 1, 1, 2, 3 }, 0);
            }

            context.AddMesh(m_Arcs[0], m_PrewarmMesh, m_Arcs[0].sharedMaterials);

            if (m_Sparks != null)
            {
                context.AddParticles(m_Sparks);
            }

            context.Render();
        }

        private void OnDestroy()
        {
            m_Tween?.Kill();
            m_Disposables.Dispose();
            m_IsPlaySound.Dispose();

            // Effect на время удара стоял на камере игрока - уходит вместе с этим объектом.
            if (m_Effect != null && m_Effect.parent != m_EffectParent)
            {
                Destroy(m_Effect.gameObject);
            }

            if (m_PrewarmMesh != null)
            {
                Destroy(m_PrewarmMesh);
            }

            if (m_Flash != null)
            {
                Destroy(m_Flash.gameObject);
            }
        }
    }
}
