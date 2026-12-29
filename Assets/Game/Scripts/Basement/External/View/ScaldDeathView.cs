using DG.Tweening;
using Game.Scripts.Audio.Interfaces;
using Game.Scripts.Basement.Controllers;
using Game.Scripts.Contracts;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Game.Scripts.Basement.View
{
    /// <summary>
    /// Ожог от первого лица (<see cref="ScaldDeathController"/>): экран белеет от пара, сквозь белое проступает красное,
    /// камеру отбрасывает от струи и роняет набок. Дальше экран темнеет - это уже контроллер. Камера двигается только
    /// смещением поверх взгляда игрока (IPlayerCameraOffset). Звук - SoundPlayer на этом же объекте (ISoundPlay).
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(132)]
    public class ScaldDeathView : MonoBehaviour, ISequence, ISoundPlay
    {
        // В сцене без игрока показывать некому.
        [Inject(IsOptional = true)] private IPlayerCameraOffset m_CameraOffset;

        [SerializeField] private ScaldDeathController m_Death;

        [Header("Экран")]
        [Tooltip("Цвет пара.")]
        [SerializeField] private Color m_SteamColor = new(0.93f, 0.93f, 0.9f, 1f);
        [Tooltip("Цвет ожога.")]
        [SerializeField] private Color m_BurnColor = new(0.55f, 0.03f, 0.02f, 1f);
        [Tooltip("Рисунок ожога: белое пятно с прозрачной серединой. Пусто - ровная заливка.")]
        [SerializeField] private Texture2D m_BurnTexture;
        [Tooltip("Белизна экрана за время ожога (0..1).")]
        [SerializeField] private AnimationCurve m_SteamAlpha = new(new Keyframe(0f, 0f), new Keyframe(0.07f, 0.95f), new Keyframe(0.22f, 0.8f), new Keyframe(0.6f, 0.25f), new Keyframe(1f, 0.1f));
        [Tooltip("Краснота экрана за время ожога (0..1).")]
        [SerializeField] private AnimationCurve m_BurnAlpha = new(new Keyframe(0f, 0f), new Keyframe(0.12f, 0.15f), new Keyframe(0.45f, 0.95f), new Keyframe(1f, 1f));

        [Header("Камера")]
        [Tooltip("Насколько дёргается камера, градусы.")]
        [SerializeField] private Vector3 m_ShakeRotation = new(2.5f, 3f, 4f);
        [Tooltip("Насколько отбрасывает от струи, м.")]
        [SerializeField, Min(0f)] private float m_RecoilDistance = 0.35f;
        [Tooltip("Куда поворачивается камера, упав, градусы.")]
        [SerializeField] private Vector3 m_FallRotation = new(-12f, 10f, 58f);
        [Tooltip("Куда сдвигается камера, упав, м.")]
        [SerializeField] private Vector3 m_FallPosition = new(0f, -1.1f, 0f);
        [Tooltip("Какая доля ожога - падение (в конце).")]
        [SerializeField, Range(0.05f, 0.9f)] private float m_FallShare = 0.45f;

        private readonly CompositeDisposable m_Disposables = new();
        private readonly Subject<Unit> m_IsPlaySound = new();
        private GameObject m_Screen;
        private Graphic m_Steam;
        private Graphic m_Burn;
        private Vector3 m_Recoil;
        private Tween m_Tween;

        public Subject<Unit> IsPlaySound => m_IsPlaySound;

        public void MethodInit()
        {
        }

        public void MethodStart()
        {
            if (m_Death == null)
            {
                Debug.LogWarning($"[{nameof(ScaldDeathView)}] {name}: не назначена смерть от пара (ScaldDeathController).", this);
                return;
            }

            m_Death.IsScalding
                .Where(isScalding => isScalding)
                .Subscribe(_ => Play())
                .AddTo(m_Disposables);
        }

        private void Play()
        {
            EnsureScreen();
            m_IsPlaySound.OnNext(Unit.Default);

            var mainCamera = Camera.main;
            m_Recoil = Vector3.back;

            if (mainCamera != null)
            {
                var away = mainCamera.transform.position - m_Death.Source;
                away.y = 0f;
                m_Recoil = mainCamera.transform.InverseTransformDirection(away.normalized);
            }

            m_Tween?.Kill();
            float progress = 0f;
            m_Tween = DOTween.To(() => progress, value => SetProgress(progress = value), 1f, m_Death.ScaldDuration)
                .SetEase(Ease.Linear);
        }

        private void SetProgress(float progress)
        {
            SetAlpha(m_Steam, m_SteamColor, m_SteamAlpha.Evaluate(progress));
            // Красное бьётся, как пульс.
            float pulse = 0.88f + 0.12f * Mathf.Sin(progress * m_Death.ScaldDuration * 14f);
            SetAlpha(m_Burn, m_BurnColor, m_BurnAlpha.Evaluate(progress) * pulse);

            if (m_CameraOffset == null || m_CameraOffset is Object cameraObject && cameraObject == null)
            {
                return;
            }

            float fall = Mathf.InverseLerp(1f - m_FallShare, 1f, progress);
            float fallShape = fall * fall * (3f - 2f * fall);
            float shake = (1f - fall) * Mathf.Clamp01(progress * 12f);
            float recoil = 1f - Mathf.Pow(1f - Mathf.Clamp01(progress * 4f), 3f);
            float time = Time.time * 17f;
            var jitter = new Vector3(Mathf.PerlinNoise(time, 0f) - 0.5f, Mathf.PerlinNoise(time, 7f) - 0.5f, Mathf.PerlinNoise(time, 13f) - 0.5f) * (2f * shake);
            m_CameraOffset.RotationOffset = Vector3.Scale(jitter, m_ShakeRotation) + m_FallRotation * fallShape;
            m_CameraOffset.PositionOffset = m_Recoil * (m_RecoilDistance * recoil) + m_FallPosition * fallShape;
        }

        private static void SetAlpha(Graphic graphic, Color color, float alpha)
        {
            color.a *= Mathf.Clamp01(alpha);
            graphic.color = color;
        }

        /// <summary>
        /// Слой поверх интерфейса, под затемнением смерти (NpcScreenFade - самый верхний). Уходит вместе со сценой.
        /// </summary>
        private void EnsureScreen()
        {
            if (m_Screen != null)
            {
                return;
            }

            m_Screen = new GameObject("ScaldScreen", typeof(Canvas));

            if (gameObject.scene.IsValid() && gameObject.scene.isLoaded)
            {
                SceneManager.MoveGameObjectToScene(m_Screen, gameObject.scene);
            }

            var canvas = m_Screen.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = short.MaxValue - 2;
            m_Steam = AddLayer("Steam", null);
            m_Burn = AddLayer("Burn", m_BurnTexture);
        }

        private Graphic AddLayer(string layerName, Texture2D texture)
        {
            var image = new GameObject(layerName, typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            image.transform.SetParent(m_Screen.transform, false);
            image.rectTransform.anchorMin = Vector2.zero;
            image.rectTransform.anchorMax = Vector2.one;
            image.rectTransform.offsetMin = Vector2.zero;
            image.rectTransform.offsetMax = Vector2.zero;
            image.texture = texture;
            image.color = Color.clear;
            image.raycastTarget = false;
            return image;
        }

        private void OnDestroy()
        {
            m_Tween?.Kill();
            m_Disposables.Dispose();
            m_IsPlaySound.Dispose();

            if (m_Screen != null)
            {
                Destroy(m_Screen);
            }
        }
    }
}
