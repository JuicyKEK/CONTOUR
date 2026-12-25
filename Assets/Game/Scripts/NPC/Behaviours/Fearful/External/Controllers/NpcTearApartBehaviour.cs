using System;
using System.Collections.Generic;
using System.Threading;
using AZE.AdvancedFirstPerson;
using Cysharp.Threading.Tasks;
using DG.Tweening;
using Game.Scripts.Contracts;
using Game.Scripts.LocationState.Runtime.Controllers;
using Game.Scripts.NPC.Runtime.Controllers;
using Game.Scripts.NPC.Runtime.Interfaces;
using Game.Scripts.Pickup;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Game.Scripts.NPC.Behaviours.Fearful.Controllers
{
    /// <summary>
    /// Игрок разрывает монстра (E по нему, когда он забился в угол - INpcTearTarget.CanBeTorn) и достаёт из щели ключ
    /// (слова владельца: «после анимации, должно сразу появится окно подбора предмета»):
    ///  1. игрока хватает анимация: управление отобрано, камера переезжает в кость глаз игрока в скелете монстра (Eye) за
    ///     View Blend Seconds, тело игрока - под неё; монстр играет разрыв (Tear Key), руки игрока - свой клип
    ///     (PlayerHandsTearView, по Phase);
    ///  2. с Key Show Seconds ключ (Key) виден в руке игрока; с Key Grip Seconds (рука его схватила) он держится за палец
    ///     жёстко, а с Key Light Seconds его подсвечивает слабая лампа у глаз игрока - только его (свой слой света);
    ///  3. на Window Seconds (конец клипа) монстр мёртв (тело остаётся), и ключ подбирается тем же путём, что с пола
    ///     (IPlayerInteractor): окно подбора берёт его прямо из пальцев. Вид всё это время в глазах анимации - руки и ключ
    ///     перед игроком, неподвижно (Hold View Until Window): копия ключа летит в окно с этого же вида. Когда окно закрыло вид
    ///     (копия долетела до камеры), руки убираются, ключ с ними, а вид под окном встаёт в обычную камеру игрока (тело
    ///     повёрнуто туда, куда он смотрел в анимации, наклон взгляда - как до разрыва); окно закрылось - игрока отпускают, он
    ///     стоит и смотрит без скачка. Потом инвентарь. Окно закрылось, а ключ не подобран (отказались, подбор не прошёл) -
    ///     ключ ложится на пол под собой, его можно подобрать как обычный предмет. Hold View Until Window выключен - прежнее:
    ///     за View Return Seconds до окна вид плавно возвращается в камеру игрока, и на окне игрока отпускают;
    ///  4. монстр мёртв уже при загрузке (разорвали до сохранения), а ключ не подобран (игру закрыли, пока было открыто окно
    ///     подбора, или ключ взяли, но не сохранились) - ключ лежит на полу перед телом, его можно подобрать. Подобранный ключ
    ///     после загрузки удаляет его же сохранение (PickupStateSaver) - второго ключа не бывает.
    /// Вешается на объект монстра; точка взаимодействия (NpcInteractionPoint) указывает сюда.
    /// </summary>
    [JDIMonoController]
    public class NpcTearApartBehaviour : MonoBehaviour, INpcInteractionBehaviour, ISequence, INpcTearKey
    {
        private const string DefaultEyeBone = "PlayerEye";
        private const string DefaultKeyFinger = "Index3.R";
        // Копия ключа в окне подбора сдвинулась за кадр меньше чем на столько (м) - долетела до камеры.
        private const float WindowCopyStillDistance = 0.00001f;
        // Не подобранный ключ ищет пол под собой не глубже этого (м).
        private const float KeyFloorSearchDistance = 3f;
        // После загрузки тело встаёт на сохранённое место, когда бот запустится; дольше этого (с) ключ его не ждёт.
        private const float LoadBodyWaitSeconds = 5f;

        [Tooltip("Монстр (INpcTearTarget, FearfulBehaviour). Пусто - на этом же объекте.")]
        [SerializeField] private MonoBehaviour m_Target;

        [Header("Анимация")]
        [Tooltip("Ключ анимации/звука разрыва (профиль бота) или имя состояния аниматора монстра.")]
        [SerializeField] private string m_TearKey = "Tear_Death";
        [Tooltip("Кость глаз игрока в скелете монстра: камера игрока идёт за ней (ось Y - вверх, Z - куда он смотрит). " +
                 "Пусто - ищется кость PlayerEye.")]
        [SerializeField] private Transform m_Eye;
        [Tooltip("За сколько секунд вид игрока переезжает в глаза анимации, а тело - под них.")]
        [SerializeField, Min(0f)] private float m_ViewBlendSeconds = 0.4f;
        [Tooltip("С какой секунды разрыва открывается окно подбора ключа - конец клипа.")]
        [SerializeField, Min(0f)] private float m_WindowSeconds = 10f;
        [Tooltip("За сколько секунд до окна вид игрока возвращается из глаз анимации в его обычную камеру (если вид не ждёт окна " +
                 "- Hold View Until Window выключен).")]
        [SerializeField, Min(0f)] private float m_ViewReturnSeconds = 0.3f;
        [Tooltip("Вид остаётся в глазах анимации (руки и ключ перед игроком, неподвижно), пока окно подбора не закроет его: ключ " +
                 "летит из пальцев в окно с этого же вида; под закрытым окном руки убираются, вид - в обычной камере игрока. " +
                 "Выключено - прежнее: вид возвращается в камеру игрока за View Return Seconds до окна.")]
        [SerializeField] private bool m_HoldViewUntilWindow = true;
        [Tooltip("Под закрытым окном подбора вид плавно уходит из глаз анимации в обычную камеру игрока за столько секунд " +
                 "реального времени (в окне игра на паузе). 0 - сразу, одним кадром. Окно закрыли раньше - вид сразу в камере игрока.")]
        [SerializeField, Min(0f)] private float m_ViewGlideSeconds = 0.7f;

        [Header("Ключ")]
        [Tooltip("Ключ (Key_Utility: подбор, окно подбора, сохранение) - на кости ключа в руке игрока, выключен до Key Show " +
                 "Seconds.")]
        [SerializeField] private GameObject m_Key;
        [Tooltip("С какой секунды разрыва ключ виден в руке.")]
        [SerializeField, Min(0f)] private float m_KeyShowSeconds = 7.07f;
        [Tooltip("Окно подбора берёт ключ прямо из руки, и руки видны, пока окно не закроет вид (копия ключа долетела до " +
                 "камеры). Дольше этого (секунды реального времени - в окне игра на паузе) руки не ждут.")]
        [SerializeField, Min(0f)] private float m_WindowCoverMaxSeconds = 1f;
        [Tooltip("Монстр мёртв уже при загрузке, а ключ не подобран: ключ лежит на полу на столько метров перед телом.")]
        [SerializeField, Min(0f)] private float m_LoadKeyDistance = 0.5f;
        [Tooltip("С какой секунды разрыва ключ держится за палец жёстко (рука его схватила): до окна подбора он едет за пальцем, " +
                 "а не за своей костью. 0 - не держится.")]
        [SerializeField, Min(0f)] private float m_KeyGripSeconds = 6.533f;
        [Tooltip("Палец, за который держится ключ (кость рук игрока). Пусто - ищется Index3.R рядом с костью ключа.")]
        [SerializeField] private Transform m_KeyFinger;

        [Header("Свет на ключе")]
        [Tooltip("С какой секунды разрыва ключ в руке подсвечен слабой лампой у глаз игрока - до окна подбора (в тёмном месте " +
                 "металлический ключ без отражений чёрный). Лампа светит только на свой слой (Key Light Layer), его на это время " +
                 "получает только ключ; материал ключа не меняется. 0 - без лампы.")]
        [SerializeField, Min(0f)] private float m_KeyLightSeconds = 6.533f;
        [Tooltip("Яркость лампы на ключе.")]
        [SerializeField, Min(0f)] private float m_KeyLightIntensity = 0.3f;
        [Tooltip("Радиус лампы на ключе (м).")]
        [SerializeField, Min(0.05f)] private float m_KeyLightRange = 1f;
        [Tooltip("Цвет лампы на ключе.")]
        [SerializeField] private Color m_KeyLightColor = new(1f, 0.95f, 0.88f);
        [Tooltip("Где лампа относительно глаз игрока (м; X - вправо, Y - вверх, Z - вперёд).")]
        [SerializeField] private Vector3 m_KeyLightOffset = new(0f, 0.08f, -0.05f);
        [Tooltip("Слой света лампы на ключе (Rendering Layer): лампа светит только на него, на это время его получает только ключ.")]
        [SerializeField] private RenderingLayerMask m_KeyLightLayer = 1u << 6;
        [Tooltip("За сколько секунд лампа на ключе включается.")]
        [SerializeField, Min(0f)] private float m_KeyLightFadeSeconds = 0.2f;

        [Inject] private IPlayerCapture m_PlayerCapture;
        [Inject] private IPlayerInteractor m_Interactor;
        [Inject] private IPlayerMoveController m_PlayerMoveController;
        [Inject] private IItemInspection m_Inspection;
        [Inject] private IItemInspectionStage m_InspectionStage;
        [Inject] private List<IPlayerControlHandle> m_ControlHandles;

        private readonly ReactiveProperty<NpcTearPhase> m_Phase = new(NpcTearPhase.None);
        private INpcTearTarget m_TearTarget;
        private CancellationTokenSource m_Cancellation;
        private Transform m_ViewProxy;
        private bool m_IsHoldingPlayer;
        private readonly CompositeDisposable m_Disposables = new();
        // Наклон взгляда до разрыва - его вернёт поимка (Release): вид под окном встаёт ровно туда.
        private Quaternion m_StartPitch = Quaternion.identity;
        private bool m_IsKeyGripUsed;
        private Transform m_KeyFingerUsed;
        private Transform m_KeyParent;
        private Vector3 m_KeyLocalPosition;
        private Quaternion m_KeyLocalRotation;
        private bool m_IsKeyLightUsed;
        private Light m_KeyLight;
        private Tween m_KeyLightFade;
        private Sequence m_ViewGlide;
        private readonly List<Renderer> m_KeyLitRenderers = new();
        private readonly List<uint> m_KeyLitMasks = new();

        /// <summary>Ход разрыва (для вьюх).</summary>
        public ReadOnlyReactiveProperty<NpcTearPhase> Phase => m_Phase;

        /// <summary>Сколько секунд идёт разрыв.</summary>
        public float TearTime { get; private set; }

        /// <summary>Ключ разрыва (Key) - только для чтения, для видов в префабе модели.</summary>
        public GameObject TearKey => m_Key;

        private INpcTearTarget Target => m_TearTarget ??= m_Target as INpcTearTarget ?? GetComponent<INpcTearTarget>();

        private PlayerMovementStateMachine PlayerMovement => m_PlayerMoveController as PlayerMovementStateMachine;

        public void OnPlayerInteracted(NpcController controller)
        {
            if (m_Phase.Value != NpcTearPhase.None || Target == null || !Target.CanBeTorn.CurrentValue)
            {
                return;
            }

            if (m_PlayerCapture == null || m_Interactor == null || m_Key == null)
            {
                Debug.LogWarning($"[NPC] '{name}': разрыв не начат - нет захвата игрока (IPlayerCapture), взаимодействия " +
                                 "игрока (IPlayerInteractor) или ключа (Key).", this);
                return;
            }

            CancelTear();
            m_Cancellation = new CancellationTokenSource();
            TearAsync(controller, m_Cancellation.Token).Forget();
        }

        private async UniTaskVoid TearAsync(NpcController npc, CancellationToken token)
        {
            try
            {
                var playerCamera = PlayerMovement != null ? PlayerMovement.CameraTransform : null;
                m_StartPitch = playerCamera != null ? playerCamera.localRotation : Quaternion.identity;
                m_IsKeyGripUsed = false;
                m_IsKeyLightUsed = false;
                Target.BeginTear();
                m_PlayerCapture.Capture(npc.transform);
                m_IsHoldingPlayer = true;
                var eye = FindEye(npc);

                if (eye != null)
                {
                    m_PlayerCapture.AttachView(eye, m_ViewBlendSeconds);
                }

                // Скулёж из угла не звучит поверх разрыва: состояние поведения при нём не меняется, голос стихает здесь.
                npc.StopVoice();
                npc.PlayAnimationSound(m_TearKey);
                TearTime = 0f;
                m_Phase.Value = NpcTearPhase.Tearing;

                bool isHoldingView = m_HoldViewUntilWindow && eye != null;
                float returnAt = isHoldingView ? m_WindowSeconds : Mathf.Max(0f, m_WindowSeconds - m_ViewReturnSeconds);
                await PlayUntilAsync(returnAt, token);

                if (eye != null && !isHoldingView)
                {
                    await ReturnViewAsync(eye, token);
                }

                await PlayUntilAsync(m_WindowSeconds, token);
                await GiveKeyAsync(isHoldingView ? eye : null, token);
            }
            catch (OperationCanceledException)
            {
                // Прервали (объект выключен): игрока отпускает finally.
            }
            finally
            {
                ReleasePlayer();
                StopKeyLight();
                RestoreKeyParent();
            }
        }

        private async UniTask PlayUntilAsync(float seconds, CancellationToken token)
        {
            while (TearTime < seconds)
            {
                await UniTask.Yield(PlayerLoopTiming.Update, token);
                Advance(Time.deltaTime);
            }
        }

        private void Advance(float deltaTime)
        {
            TearTime += deltaTime;

            if (TearTime >= m_KeyShowSeconds && !m_Key.activeSelf)
            {
                m_Key.SetActive(true);
            }

            if (m_KeyGripSeconds > 0f && !m_IsKeyGripUsed && TearTime >= m_KeyGripSeconds)
            {
                GripKey();
            }

            if (m_KeyLightSeconds > 0f && !m_IsKeyLightUsed && TearTime >= m_KeyLightSeconds)
            {
                StartKeyLight();
            }
        }

        // Рука схватила ключ: дальше он едет за пальцем, а не за своей костью (кость ключа в клипе гуляет от пальцев на миллиметры).
        private void GripKey()
        {
            m_IsKeyGripUsed = true;
            var key = m_Key.transform;
            var finger = m_KeyFinger != null ? m_KeyFinger : FindNear(key.parent, DefaultKeyFinger);

            if (finger == null)
            {
                Debug.LogWarning($"[NPC] '{name}': нет пальца '{DefaultKeyFinger}' рядом с ключом - ключ едет за своей костью.", this);
                return;
            }

            m_KeyParent = key.parent;
            m_KeyLocalPosition = key.localPosition;
            m_KeyLocalRotation = key.localRotation;
            m_KeyFingerUsed = finger;
            key.SetParent(finger, true);
        }

        // Ключ снова на своей кости (если он ещё в пальцах: его не подобрали и не положили на пол).
        private void RestoreKeyParent()
        {
            var finger = m_KeyFingerUsed;
            m_KeyFingerUsed = null;

            if (finger == null || m_Key == null || m_KeyParent == null || m_Key.transform.parent != finger)
            {
                return;
            }

            var key = m_Key.transform;
            key.SetParent(m_KeyParent, false);
            key.SetLocalPositionAndRotation(m_KeyLocalPosition, m_KeyLocalRotation);
        }

        // Слабая лампа у глаз игрока: светит только на свой слой, его на это время получают только рендереры ключа.
        private void StartKeyLight()
        {
            m_IsKeyLightUsed = true;

            if (m_Eye == null || m_KeyLightIntensity <= 0f)
            {
                return;
            }

            var lightObject = new GameObject("TearKeyLight");
            lightObject.transform.SetParent(m_Eye, false);
            lightObject.transform.localPosition = m_KeyLightOffset;
            m_KeyLight = lightObject.AddComponent<Light>();
            m_KeyLight.type = LightType.Point;
            m_KeyLight.range = m_KeyLightRange;
            m_KeyLight.color = m_KeyLightColor;
            m_KeyLight.intensity = 0f;
            m_KeyLight.shadows = LightShadows.None;
            m_KeyLight.renderMode = LightRenderMode.ForcePixel;
            // Слой света URP берёт из UniversalAdditionalLightData (он же ставит и Light.renderingLayerMask).
            m_KeyLight.GetUniversalAdditionalLightData().renderingLayers = m_KeyLightLayer;

            uint layer = m_KeyLightLayer;

            foreach (var keyRenderer in m_Key.GetComponentsInChildren<Renderer>(true))
            {
                m_KeyLitRenderers.Add(keyRenderer);
                m_KeyLitMasks.Add(keyRenderer.renderingLayerMask);
                keyRenderer.renderingLayerMask |= layer;
            }

            m_KeyLightFade = m_KeyLight.DOIntensity(m_KeyLightIntensity, m_KeyLightFadeSeconds).SetEase(Ease.OutSine);
        }

        private void StopKeyLight()
        {
            m_KeyLightFade?.Kill();
            m_KeyLightFade = null;

            if (m_KeyLight != null)
            {
                Destroy(m_KeyLight.gameObject);
            }

            m_KeyLight = null;

            for (int i = 0; i < m_KeyLitRenderers.Count; i++)
            {
                if (m_KeyLitRenderers[i] != null)
                {
                    m_KeyLitRenderers[i].renderingLayerMask = m_KeyLitMasks[i];
                }
            }

            m_KeyLitRenderers.Clear();
            m_KeyLitMasks.Clear();
        }

        /// <summary>
        /// Вид игрока возвращается из глаз анимации в его камеру: к концу камера там же, где будет после того, как игрока
        /// отпустят, - без скачка (как HandsBouquetController). Тело повёрнуто туда, куда игрок смотрел в анимации.
        /// </summary>
        private async UniTask ReturnViewAsync(Transform eye, CancellationToken token)
        {
            var movement = PlayerMovement;
            var playerCamera = movement != null ? movement.CameraTransform : null;

            if (playerCamera == null || m_ViewReturnSeconds <= 0f)
            {
                return;
            }

            var proxy = GetViewProxy();
            proxy.SetPositionAndRotation(eye.position, eye.rotation);
            m_PlayerCapture.AttachView(proxy);
            movement.transform.rotation = Quaternion.Euler(0f, eye.eulerAngles.y, 0f);
            float time = 0f;

            while (time < m_ViewReturnSeconds)
            {
                await UniTask.Yield(PlayerLoopTiming.Update, token);
                time += Time.deltaTime;
                Advance(Time.deltaTime);
                float progress = DOVirtual.EasedValue(0f, 1f, Mathf.Clamp01(time / m_ViewReturnSeconds), Ease.InOutSine);
                proxy.SetPositionAndRotation(
                    Vector3.Lerp(eye.position, playerCamera.position, progress),
                    Quaternion.Slerp(eye.rotation, playerCamera.rotation, progress));
            }
        }

        /// <summary>
        /// Окно подбора закрыло вид: вид встаёт туда, где будет камера игрока, когда его отпустят, - тело повёрнуто туда, куда он
        /// смотрел в анимации, наклон взгляда - как до разрыва (его вернёт поимка). Скачок вида спрятан под окном.
        /// </summary>
        private void ShowPlayerViewUnderWindow(Transform eye)
        {
            var movement = PlayerMovement;
            var playerCamera = movement != null ? movement.CameraTransform : null;

            if (playerCamera == null)
            {
                return;
            }

            movement.transform.rotation = Quaternion.Euler(0f, eye.eulerAngles.y, 0f);
            playerCamera.localRotation = m_StartPitch;
            var proxy = GetViewProxy();
            KillViewGlide();

            if (m_ViewGlideSeconds <= 0f)
            {
                proxy.SetPositionAndRotation(playerCamera.position, playerCamera.rotation);
                m_PlayerCapture.AttachView(proxy);
                return;
            }

            // Вид едет из глаз анимации в камеру игрока под размытым окном - плавно, без рывка картинки за окном.
            proxy.SetPositionAndRotation(eye.position, eye.rotation);
            m_PlayerCapture.AttachView(proxy);
            m_ViewGlide = DOTween.Sequence()
                .Join(proxy.DOMove(playerCamera.position, m_ViewGlideSeconds).SetEase(Ease.InOutSine))
                .Join(proxy.DORotateQuaternion(playerCamera.rotation, m_ViewGlideSeconds).SetEase(Ease.InOutSine))
                .SetUpdate(true)
                .SetLink(proxy.gameObject);
        }

        private void KillViewGlide()
        {
            m_ViewGlide?.Kill();
            m_ViewGlide = null;
        }

        public void MethodInit()
        {
        }

        public void MethodStart()
        {
            var deathState = m_Target as INpcDeathState ?? GetComponent<INpcDeathState>();

            if (deathState == null || m_Key == null)
            {
                return;
            }

            // Мёртв, а разрыва в этой игре не было - значит, загрузили сохранение с мёртвым монстром.
            deathState.IsDead
                .Where(isDead => isDead && m_Phase.Value == NpcTearPhase.None)
                .Take(1)
                .Subscribe(_ => RestoreKeyAfterLoadAsync(this.GetCancellationTokenOnDestroy()).Forget())
                .AddTo(m_Disposables);
        }

        private bool IsWindowOpen => m_Inspection != null && m_Inspection.IsInspecting;

        // Конец разрыва: монстр мёртв, и окно подбора берёт ключ прямо из пальцев, руки видны. Руки (с ними и ключ) убираются
        // одним кадром, когда окно закрыло вид. heldEye не null - вид до этого в глазах анимации (окну нужен лишь игрок, который
        // может двигаться), а под закрытым окном встаёт в камеру игрока; отпускают игрока, когда окно закрылось. Иначе игрока
        // отпускают сразу. Окно закрылось, а ключ не подобран - он ложится на пол: в воздухе ключ не остаётся.
        private async UniTask GiveKeyAsync(Transform heldEye, CancellationToken token)
        {
            m_Key.SetActive(true);
            Target.FinishTear();
            var movement = PlayerMovement;
            bool isHoldingView = heldEye != null && movement != null && m_IsHoldingPlayer;

            if (isHoldingView)
            {
                // Окно подбора открывается только у игрока, который может двигаться (ItemInspectionPlayerLock.IsPlayerBusy);
                // вид при этом остаётся в глазах анимации - окно возьмёт камеру оттуда.
                movement.SetCanMovement(true);
            }
            else
            {
                ReleasePlayer();
            }

            if (m_Key.TryGetComponent(out IInteraction pickup))
            {
                m_Interactor.InteractWith(pickup);
            }
            else
            {
                Debug.LogWarning($"[NPC] '{name}': на ключе '{m_Key.name}' нет подбора (IInteraction) - окно подбора не открыто.", this);
            }

            if (IsWindowOpen)
            {
                await WaitWindowCoversViewAsync(token);
            }

            StopKeyLight();
            RestoreKeyParent();
            m_Phase.Value = NpcTearPhase.Done;

            if (isHoldingView)
            {
                if (IsWindowOpen)
                {
                    ShowPlayerViewUnderWindow(heldEye);
                }
                else
                {
                    ReleasePlayer();
                }
            }

            while (IsWindowOpen)
            {
                await UniTask.Yield(PlayerLoopTiming.Update, token);
            }

            // Вид уже в камере игрока (под окном) или едет туда - отпускаем в неё же, без скачка.
            ReleasePlayer();

            if (m_Key != null && !IsKeyPickedUp())
            {
                DropKey(m_Key.transform.position);
            }
        }

        /// <summary>
        /// Монстр мёртв уже при загрузке, а ключ не подобран: ключ ложится на пол перед телом. Тело встаёт на сохранённое
        /// место, когда бот запустится (FearfulBehaviour выключает NpcController), - ключ ждёт этого. Подобранный ключ к этому
        /// времени уже удалён его сохранением (PickupStateSaver).
        /// </summary>
        private async UniTaskVoid RestoreKeyAfterLoadAsync(CancellationToken token)
        {
            try
            {
                var npc = GetComponent<NpcController>();
                float time = 0f;

                while (npc != null && npc.enabled && time < LoadBodyWaitSeconds)
                {
                    await UniTask.Yield(PlayerLoopTiming.Update, token);
                    time += Time.unscaledDeltaTime;
                }

                await UniTask.Yield(PlayerLoopTiming.Update, token);

                if (m_Key == null || m_Phase.Value != NpcTearPhase.None || IsKeyPickedUp())
                {
                    return;
                }

                DropKey(transform.position + transform.forward * m_LoadKeyDistance + Vector3.up * 0.5f);
            }
            catch (OperationCanceledException)
            {
                // Монстр удалён вместе со сценой.
            }
        }

        /// <summary>
        /// Ждёт, пока окно подбора закроет вид: его копия ключа летит из руки к камере и встаёт (окно закрылось раньше - не
        /// ждёт). Время реальное: в окне игра на паузе.
        /// </summary>
        private async UniTask WaitWindowCoversViewAsync(CancellationToken token)
        {
            var copy = m_InspectionStage != null ? m_InspectionStage.Item : null;

            if (copy == null)
            {
                return;
            }

            Vector3 lastPosition = copy.position;
            bool hasMoved = false;
            float time = 0f;

            while (time < m_WindowCoverMaxSeconds && IsWindowOpen)
            {
                await UniTask.Yield(PlayerLoopTiming.Update, token);
                time += Time.unscaledDeltaTime;
                copy = m_InspectionStage.Item;

                if (copy == null)
                {
                    return;
                }

                bool isMoving = (copy.position - lastPosition).sqrMagnitude > WindowCopyStillDistance * WindowCopyStillDistance;
                lastPosition = copy.position;

                if (isMoving)
                {
                    hasMoved = true;
                }
                else if (hasMoved)
                {
                    return;
                }
            }
        }

        private bool IsKeyPickedUp()
        {
            if (m_Key.TryGetComponent(out PickupStateSaver saver) && saver.IsPickedUp)
            {
                return true;
            }

            return m_Key.TryGetComponent(out IPickupObject pickupObject) && pickupObject.IsPickedUp.CurrentValue;
        }

        /// <summary>
        /// Ключ не подобран: он отцепляется от руки и ложится плашмя на пол под точкой from (нет пола - под игроком).
        /// </summary>
        private void DropKey(Vector3 from)
        {
            var key = m_Key.transform;
            key.SetParent(null, true);
            LayFlat(key);
            m_Key.SetActive(true);
            var player = PlayerMovement;

            if (!TryFindFloor(from, out var floor) &&
                !(player != null && TryFindFloor(player.transform.position + Vector3.up * 0.5f, out floor)))
            {
                Debug.LogWarning($"[NPC] '{name}': ключ '{m_Key.name}' не подобран, а пола под ним нет - остался, где был.", this);
                return;
            }

            float bottom = key.position.y;

            foreach (var keyRenderer in m_Key.GetComponentsInChildren<Renderer>())
            {
                if (keyRenderer.enabled)
                {
                    bottom = Mathf.Min(bottom, keyRenderer.bounds.min.y);
                }
            }

            key.position = new Vector3(floor.x, floor.y + (key.position.y - bottom), floor.z);
            Debug.Log($"[NPC] '{name}': ключ '{m_Key.name}' не подобран - лежит на полу.", this);
        }

        // Самая тонкая ось меша ключа - вверх: ключ лежит, а не стоит.
        private static void LayFlat(Transform key)
        {
            var filter = key.GetComponentInChildren<MeshFilter>(true);

            if (filter == null || filter.sharedMesh == null)
            {
                return;
            }

            var meshTransform = filter.transform;
            Vector3 scale = meshTransform.lossyScale;
            Vector3 size = Vector3.Scale(filter.sharedMesh.bounds.size, new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z)));
            Vector3 axis = size.x <= size.y && size.x <= size.z ? meshTransform.right
                : size.y <= size.z ? meshTransform.up : meshTransform.forward;

            if (Vector3.Dot(axis, Vector3.up) < 0f)
            {
                axis = -axis;
            }

            key.rotation = Quaternion.FromToRotation(axis, Vector3.up) * key.rotation;
        }

        private bool TryFindFloor(Vector3 from, out Vector3 point)
        {
            var hits = Physics.RaycastAll(from, Vector3.down, KeyFloorSearchDistance, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);
            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            var player = PlayerMovement;

            foreach (var hit in hits)
            {
                var hitTransform = hit.collider.transform;

                if (hitTransform.IsChildOf(transform) || hitTransform.IsChildOf(m_Key.transform) ||
                    (player != null && hitTransform.IsChildOf(player.transform)))
                {
                    continue;
                }

                point = hit.point;
                return true;
            }

            point = default;
            return false;
        }

        private void ReleasePlayer()
        {
            if (!m_IsHoldingPlayer)
            {
                return;
            }

            m_IsHoldingPlayer = false;
            KillViewGlide();
            m_PlayerCapture?.Release();
        }

        private Transform FindEye(NpcController npc)
        {
            if (m_Eye != null)
            {
                return m_Eye;
            }

            m_Eye = FindChild(npc.transform, DefaultEyeBone);

            if (m_Eye == null)
            {
                Debug.LogWarning($"[NPC] '{name}': в скелете нет кости '{DefaultEyeBone}' - разрыв без вида от первого лица.", this);
            }

            return m_Eye;
        }

        // Ближайшая к from кость с таким именем: поиск в детях from, потом его родителя и выше (палец той же модели рук).
        private static Transform FindNear(Transform from, string childName)
        {
            for (var root = from; root != null; root = root.parent)
            {
                var found = FindChild(root, childName);

                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }

        private static Transform FindChild(Transform root, string childName)
        {
            foreach (Transform child in root)
            {
                if (child.name == childName)
                {
                    return child;
                }

                var found = FindChild(child, childName);

                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }

        private Transform GetViewProxy()
        {
            if (m_ViewProxy == null)
            {
                m_ViewProxy = new GameObject("TearViewProxy").transform;
                m_ViewProxy.SetParent(transform, false);
            }

            return m_ViewProxy;
        }

        private void CancelTear()
        {
            m_Cancellation?.Cancel();
            m_Cancellation?.Dispose();
            m_Cancellation = null;
        }

        private void OnDisable()
        {
            CancelTear();
        }

        private void OnDestroy()
        {
            CancelTear();
            m_Phase.Dispose();
            m_Disposables.Dispose();
        }
    }
}
