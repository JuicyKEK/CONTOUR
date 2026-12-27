using System.Threading;
using Cysharp.Threading.Tasks;
using DG.Tweening;
using Game.Scripts.NPC.Runtime.Controllers;
using Game.Scripts.NPC.Runtime.Data;
using Game.Scripts.NPC.Runtime.Interfaces;
using JuicyDI;
using JuicyDI.Attributes;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Game.Scripts.NPC.Behaviours.HoleFace.View
{
    /// <summary>
    /// Экран при убийстве HoleFace ударом в глаза. По ходу анимации убийства, в момент удара в свой глаз, в месте удара
    /// появляется красный круг с мягким краем и линиями-щупальцами (EyeStabWoundGraphic, линии слегка шевелятся), потом
    /// круг с линиями чернеет и проступает чёрное своей формы с мягким краем (у левого глаза - форма из данных, у правого -
    /// своя или та же отражённая). Тайминги, места ударов и вид - в профиле анимаций бота (INpcKillScreenEffect); дальше,
    /// как у всех убийств, темнеет весь экран (FadeAt анимации). Бот убил игрока другой анимацией - экран не меняется.
    /// Слой рисуется своим холстом поверх интерфейса, создаётся в коде (как затемнение смерти NpcScreenFade).
    /// Вид удара - в данных (Look): прежний круг или кровь в глазу (EyeHitBloodLayer: вспышка, кровь заливает зону глаза и
    /// чернеет до формы чёрного; набор A или Б).
    /// </summary>
    [JDIMonoController]
    public class EyeStabScreenView : MonoBehaviour, ISequence, IUpdateSequence
    {
        [Tooltip("Бот, чьи убийства показывает экран.")]
        [SerializeField] private NpcController m_Npc;

        [Tooltip("Аниматор модели бота: по его состоянию видно, какая анимация убийства началась.")]
        [SerializeField] private Animator m_Animator;

        [Tooltip("Порядок слоя поверх интерфейса. Выше должно оставаться затемнение смерти (NpcScreenFade, " +
                 "short.MaxValue - 1), чтобы в конце убийства оно закрыло и этот экран.")]
        [SerializeField] private int m_SortingOrder = short.MaxValue - 2;

        private Canvas m_Canvas;
        private RectTransform m_Root;
        private EyeStabWoundGraphic m_LeftWound;
        private EyeStabWoundGraphic m_RightWound;
        private RawImage m_LeftBlack;
        private RawImage m_RightBlack;
        private Sequence m_Sequence;
        private float m_SwayTime;
        private EyeHitBloodLayer m_Blood;

        // Мягкие маски чёрного (создаются по форме и ширине края из данных, пока те не поменялись).
        private Texture2D m_LeftMask;
        private Texture2D m_RightMask;
        private Texture2D m_LeftMaskShape;
        private Texture2D m_RightMaskShape;
        private float m_LeftMaskSoftness = -1f;
        private float m_RightMaskSoftness = -1f;

        // Заготовка текстур, пока идёт подготовка в фоне (PrepareInBackgroundAsync).
        private EyeHitBloodLayer.Draft m_Draft;

        /// <summary>Идёт эффект (для отладки и проверок).</summary>
        public bool IsPlaying => (m_Sequence != null && m_Sequence.IsActive() && m_Sequence.IsPlaying()) ||
                                 (m_Blood != null && m_Blood.IsPlaying);

        public void MethodInit()
        {
        }

        public void MethodStart()
        {
            if (m_Npc == null)
            {
                Debug.LogWarning($"[NPC] '{name}': у EyeStabScreenView не задан бот - экран при убийстве не меняется.", this);
                return;
            }

            // Слой, маски и кровь - заранее и в фоне, чтобы рывка не было ни в момент убийства, ни здесь.
            if (TryGetEffect(out var effect))
            {
                PrepareInBackgroundAsync(effect, destroyCancellationToken).Forget();
            }

            Hide();
            m_Npc.PlayerKilled += OnPlayerKilled;
        }

        public void CustomUpdate()
        {
            if (m_Root == null)
            {
                return;
            }

            m_Blood?.Tick(Time.deltaTime);

            bool isLeftVisible = m_LeftWound.color.a > 0f;
            bool isRightVisible = m_RightWound.color.a > 0f;

            if (!isLeftVisible && !isRightVisible)
            {
                return;
            }

            m_SwayTime += Time.deltaTime;

            if (isLeftVisible)
            {
                m_LeftWound.SetTime(m_SwayTime);
            }

            if (isRightVisible)
            {
                m_RightWound.SetTime(m_SwayTime);
            }
        }

        /// <summary>
        /// Показать эффект с секунды clipTime анимации убийства (0 - с начала). Сначала всё прозрачное.
        /// </summary>
        public void Play(NpcKillScreenEffect effect, float clipTime)
        {
            Prepare(effect);
            Hide();

            if (effect.UsesBlood && m_Blood != null)
            {
                m_Blood.Play(effect, clipTime);
                return;
            }

            m_Sequence = DOTween.Sequence().SetLink(gameObject);
            AddEye(m_Sequence, m_LeftWound, m_LeftBlack, effect.LeftHitTime, clipTime, effect);
            AddEye(m_Sequence, m_RightWound, m_RightBlack, effect.RightHitTime, clipTime, effect);
        }

        /// <summary>Убрать эффект: всё прозрачное.</summary>
        public void Hide()
        {
            m_Sequence?.Kill();
            m_Sequence = null;
            m_SwayTime = 0f;
            m_Blood?.Hide();
            SetClear(m_LeftWound);
            SetClear(m_RightWound);
            SetClear(m_LeftBlack);
            SetClear(m_RightBlack);
        }

        private void OnPlayerKilled()
        {
            PlayWhenClipStartsAsync(destroyCancellationToken).Forget();
        }

        // Анимацию убийства бот включает сразу после события - какая она, видно в следующем кадре.
        private async UniTaskVoid PlayWhenClipStartsAsync(CancellationToken token)
        {
            bool isCanceled = await UniTask.Yield(PlayerLoopTiming.Update, token).SuppressCancellationThrow();

            if (isCanceled || m_Animator == null || !TryGetEffect(out var effect))
            {
                return;
            }

            var info = m_Animator.GetCurrentAnimatorStateInfo(0);

            if (!info.IsName(effect.AnimatorState))
            {
                return;
            }

            Play(effect, info.normalizedTime * info.length);
        }

        private bool TryGetEffect(out NpcKillScreenEffect effect)
        {
            var appearance = m_Npc.Appearance;
            var profile = appearance != null && appearance.Current?.AnimationProfile != null
                ? appearance.Current.AnimationProfile
                : m_Npc.Definition != null ? m_Npc.Definition.AnimationProfile : null;
            effect = profile is INpcKillScreenEffect screen ? screen.KillScreenEffect : default;
            return effect.IsSet;
        }

        // То же, что Prepare, без остановки кадра: пиксели считает фоновый поток, текстуры создаются по одной за кадр.
        // Убийство началось раньше - Prepare уже забрал заготовку (m_Draft) и всё сделал, здесь остаток бросаем.
        private async UniTaskVoid PrepareInBackgroundAsync(NpcKillScreenEffect effect, CancellationToken token)
        {
            EnsureLayer();
            float aspect = CanvasAspect;
            var leftHit = ToScreen(effect.LeftHitPoint, effect.HitPointsAspect, aspect);
            var rightHit = ToScreen(effect.RightHitPoint, effect.HitPointsAspect, aspect);
            var draft = new EyeHitBloodLayer.Draft(effect, leftHit, rightHit);
            m_Draft = draft;
            bool isCanceled = await UniTask.RunOnThreadPool(draft.Compute, cancellationToken: token).SuppressCancellationThrow();

            if (isCanceled || m_Draft != draft)
            {
                return;
            }

            draft.IsReady = true;

            if (effect.UsesBlood)
            {
                m_Blood ??= new EyeHitBloodLayer(m_Root);
                var textures = m_Blood.CreateTextures(effect, leftHit, rightHit, draft);

                while (textures.MoveNext())
                {
                    isCanceled = await UniTask.Yield(PlayerLoopTiming.Update, token).SuppressCancellationThrow();

                    if (isCanceled || m_Draft != draft)
                    {
                        return;
                    }
                }
            }

            Prepare(effect);
        }

        // Забрать заготовку для этих данных: null - её нет, не досчитана или данные уже другие. Подготовка в фоне на этом
        // заканчивается.
        private EyeHitBloodLayer.Draft TakeDraft(NpcKillScreenEffect effect, Vector2 leftHit, Vector2 rightHit)
        {
            var draft = m_Draft;
            m_Draft = null;
            draft?.Drop();
            return draft != null && draft.IsReady && draft.IsFor(effect, leftHit, rightHit) ? draft : null;
        }

        // Слой, места ударов, форма ран и чёрного - по данным.
        private void Prepare(NpcKillScreenEffect effect)
        {
            EnsureLayer();
            var canvasRect = CanvasPixelRect;
            float aspect = CanvasAspect;
            var leftHit = ToScreen(effect.LeftHitPoint, effect.HitPointsAspect, aspect);
            var rightHit = ToScreen(effect.RightHitPoint, effect.HitPointsAspect, aspect);
            var draft = TakeDraft(effect, leftHit, rightHit);
            float unit = canvasRect.height / Mathf.Max(0.0001f, m_Canvas.scaleFactor);
            PlaceWound(m_LeftWound, effect.LeftHitPoint, effect, unit, aspect);
            PlaceWound(m_RightWound, effect.RightHitPoint, effect, unit, aspect);

            UpdateMask(ref m_LeftMask, ref m_LeftMaskShape, ref m_LeftMaskSoftness, effect.BlackMask, effect.BlackSoftness,
                draft?.LeftMask);
            UpdateMask(ref m_RightMask, ref m_RightMaskShape, ref m_RightMaskSoftness, effect.RightBlackMask, effect.BlackSoftness,
                draft?.RightMask);
            bool isRightMirrored = effect.RightBlackMask == null;
            var rightMask = isRightMirrored ? m_LeftMask : m_RightMask;
            SetBlack(m_LeftBlack, m_LeftMask, false, 0f, 0.5f);

            // правый «во весь экран»: его чёрное в конце - весь экран (кровь правого под чёрным левого, EyeHitBloodLayer)
            if (effect.RightCoversRest)
            {
                SetBlack(m_RightBlack, null, false, 0f, 1f);
            }
            else
            {
                SetBlack(m_RightBlack, rightMask, isRightMirrored && rightMask != null, 0.5f, 1f);
            }

            if (effect.UsesBlood)
            {
                m_Blood ??= new EyeHitBloodLayer(m_Root);
                m_Blood.Prepare(effect.BloodShader, effect, effect.Blood, leftHit, rightHit, m_LeftBlack, m_RightBlack, aspect, draft);
            }
        }

        // Соотношение сторон - холста (экран или цель его камеры), а не Screen: так слой верен и в окне, и в текстуре.
        private float CanvasAspect
        {
            get
            {
                var rect = CanvasPixelRect;
                return rect.width / Mathf.Max(1f, rect.height);
            }
        }

        private Rect CanvasPixelRect
        {
            get
            {
                var rect = m_Canvas != null ? m_Canvas.pixelRect : default;
                return rect.width >= 1f && rect.height >= 1f ? rect : new Rect(0f, 0f, Screen.width, Screen.height);
            }
        }

        private static void PlaceWound(EyeStabWoundGraphic wound, Vector2 hitPoint, NpcKillScreenEffect effect, float unit, float aspect)
        {
            var point = ToScreen(hitPoint, effect.HitPointsAspect, aspect);
            var rect = wound.rectTransform;
            rect.anchorMin = point;
            rect.anchorMax = point;
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = Vector2.zero;
            wound.SetShape(effect.CircleRadius, effect.CircleSoftness, effect.Tentacles, unit);
        }

        // Место удара посчитано для экрана с соотношением сторон sourceAspect; угол обзора камеры - по вертикали, так что
        // на другой ширине та же точка картинки сдвигается от центра по X обратно ширине.
        private static Vector2 ToScreen(Vector2 hitPoint, float sourceAspect, float aspect)
        {
            if (sourceAspect > 0f && aspect > 0f)
            {
                hitPoint.x = 0.5f + (hitPoint.x - 0.5f) * sourceAspect / aspect;
            }

            return hitPoint;
        }

        // ready - посчитанная прозрачность из заготовки (null - посчитать здесь).
        private static void UpdateMask(ref Texture2D mask, ref Texture2D shape, ref float softness, Texture2D newShape,
            float newSoftness, byte[] ready)
        {
            if (mask != null && shape == newShape && Mathf.Approximately(softness, newSoftness))
            {
                return;
            }

            if (mask != null)
            {
                Destroy(mask);
            }

            shape = newShape;
            softness = newSoftness;
            mask = ready != null
                ? EyeStabBlackMask.Create(ready, newShape.width, newShape.height, newShape.name)
                : EyeStabBlackMask.Build(newShape, newSoftness);
        }

        // Есть маска - чёрное во весь экран по её форме (отражённой, если надо); нет - своя половина экрана целиком.
        private static void SetBlack(RawImage black, Texture2D mask, bool isMirrored, float halfFrom, float halfTo)
        {
            var rect = black.rectTransform;
            rect.anchorMin = new Vector2(mask != null ? 0f : halfFrom, 0f);
            rect.anchorMax = new Vector2(mask != null ? 1f : halfTo, 1f);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            black.texture = mask != null ? mask : Texture2D.whiteTexture;
            black.uvRect = isMirrored ? new Rect(1f, 0f, -1f, 1f) : new Rect(0f, 0f, 1f, 1f);
        }

        // Удар в глаз в hitTime (с от начала анимации): рана краснеет за RedSeconds, потом рана и чёрное чернеют.
        private static void AddEye(Sequence sequence, EyeStabWoundGraphic wound, RawImage black, float hitTime,
            float clipTime, NpcKillScreenEffect effect)
        {
            if (hitTime < 0f)
            {
                return;
            }

            var clearRed = effect.Red;
            clearRed.a = 0f;
            wound.color = clearRed;
            float hitIn = hitTime - clipTime;
            sequence.Insert(Mathf.Max(0f, hitIn), Fade(wound, effect.Red, effect.RedSeconds));
            float blackFrom = Mathf.Max(effect.BlackFromTo.x, effect.RedSeconds);
            float blackSeconds = Mathf.Max(0f, effect.BlackFromTo.y - blackFrom);
            sequence.Insert(Mathf.Max(0f, hitIn + blackFrom), Fade(wound, Color.black, blackSeconds));
            sequence.Insert(Mathf.Max(0f, hitIn + blackFrom), Fade(black, Color.black, blackSeconds));
        }

        private static Tween Fade(Graphic graphic, Color target, float seconds)
        {
            return DOTween.To(() => graphic.color, c => graphic.color = c, target, seconds);
        }

        private static void SetClear(Graphic graphic)
        {
            if (graphic == null)
            {
                return;
            }

            var color = graphic.color;
            color.a = 0f;
            graphic.color = color;
        }

        // Свой холст поверх интерфейса: чёрное обоих глаз, над ним раны. Уходит вместе со сценой бота.
        private void EnsureLayer()
        {
            if (m_Root != null)
            {
                return;
            }

            var root = new GameObject("EyeStabScreen", typeof(Canvas));
            SceneManager.MoveGameObjectToScene(root, gameObject.scene);
            m_Canvas = root.GetComponent<Canvas>();
            m_Canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            m_Canvas.sortingOrder = m_SortingOrder;
            m_Root = (RectTransform)root.transform;

            m_LeftBlack = CreateBlack("LeftBlack");
            m_RightBlack = CreateBlack("RightBlack");
            m_LeftWound = CreateWound("LeftWound");
            m_RightWound = CreateWound("RightWound");
        }

        private RawImage CreateBlack(string objectName)
        {
            var black = new GameObject(objectName, typeof(RectTransform), typeof(RawImage));
            black.transform.SetParent(m_Root, false);
            var image = black.GetComponent<RawImage>();
            image.color = new Color(0f, 0f, 0f, 0f);
            image.raycastTarget = false;
            return image;
        }

        private EyeStabWoundGraphic CreateWound(string objectName)
        {
            var wound = new GameObject(objectName, typeof(RectTransform), typeof(EyeStabWoundGraphic));
            wound.transform.SetParent(m_Root, false);
            var graphic = wound.GetComponent<EyeStabWoundGraphic>();
            graphic.color = new Color(1f, 0f, 0f, 0f);
            graphic.raycastTarget = false;
            return graphic;
        }

        private void OnDestroy()
        {
            if (m_Npc != null)
            {
                m_Npc.PlayerKilled -= OnPlayerKilled;
            }

            m_Draft?.Drop();
            m_Draft = null;
            m_Sequence?.Kill();
            m_Blood?.Dispose();

            if (m_Root != null)
            {
                Destroy(m_Root.gameObject);
            }

            if (m_LeftMask != null)
            {
                Destroy(m_LeftMask);
            }

            if (m_RightMask != null)
            {
                Destroy(m_RightMask);
            }
        }
    }
}
