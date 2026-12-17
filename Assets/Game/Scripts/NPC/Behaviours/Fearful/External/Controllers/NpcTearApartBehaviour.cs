using System;
using System.Threading;
using AZE.AdvancedFirstPerson;
using Cysharp.Threading.Tasks;
using DG.Tweening;
using Game.Scripts.Inventory;
using Game.Scripts.NPC.Runtime.Controllers;
using Game.Scripts.NPC.Runtime.Interfaces;
using Game.Scripts.Player.External.Controllers;
using Game.Scripts.Player.Runtime.Interfaces;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.Fearful.Controllers
{
    /// <summary>
    /// Игрок разрывает монстра (E по нему, когда он забился в угол - INpcTearTarget.CanBeTorn) и достаёт из щели ключ
    /// (слова владельца: «после анимации, должно сразу появится окно подбора предмета»):
    ///  1. игрока хватает анимация: управление отобрано, камера переезжает в кость глаз игрока в скелете монстра (Eye) за
    ///     View Blend Seconds, тело игрока - под неё; монстр играет разрыв (Tear Key), руки игрока - свой клип
    ///     (PlayerHandsTearView, по Phase);
    ///  2. с Key Show Seconds ключ (Key) виден в руке игрока;
    ///  3. за View Return Seconds до окна вид плавно возвращается в обычную камеру игрока, тело игрока поворачивается туда,
    ///     куда он смотрел в анимации;
    ///  4. на Window Seconds (конец клипа) игрока отпускают, монстр мёртв (тело остаётся), и ключ подбирается тем же путём,
    ///     что с пола (IPlayerInteractor): окно подбора, потом инвентарь.
    /// Вешается на объект монстра; точка взаимодействия (NpcInteractionPoint) указывает сюда.
    /// </summary>
    [JDIMonoController]
    public class NpcTearApartBehaviour : MonoBehaviour, INpcInteractionBehaviour
    {
        private const string DefaultEyeBone = "PlayerEye";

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
        [Tooltip("За сколько секунд до окна вид игрока возвращается из глаз анимации в его обычную камеру.")]
        [SerializeField, Min(0f)] private float m_ViewReturnSeconds = 0.3f;

        [Header("Ключ")]
        [Tooltip("Ключ (Key_Utility: подбор, окно подбора, сохранение) - на кости ключа в руке игрока, выключен до Key Show " +
                 "Seconds.")]
        [SerializeField] private GameObject m_Key;
        [Tooltip("С какой секунды разрыва ключ виден в руке.")]
        [SerializeField, Min(0f)] private float m_KeyShowSeconds = 7.07f;

        [Inject] private IPlayerCapture m_PlayerCapture;
        [Inject] private IPlayerInteractor m_Interactor;
        [Inject] private IPlayerMoveController m_PlayerMoveController;

        private readonly ReactiveProperty<NpcTearPhase> m_Phase = new(NpcTearPhase.None);
        private INpcTearTarget m_TearTarget;
        private CancellationTokenSource m_Cancellation;
        private Transform m_ViewProxy;
        private bool m_IsHoldingPlayer;

        /// <summary>Ход разрыва (для вьюх).</summary>
        public ReadOnlyReactiveProperty<NpcTearPhase> Phase => m_Phase;

        /// <summary>Сколько секунд идёт разрыв.</summary>
        public float TearTime { get; private set; }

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
                Target.BeginTear();
                m_PlayerCapture.Capture(npc.transform);
                m_IsHoldingPlayer = true;
                var eye = FindEye(npc);

                if (eye != null)
                {
                    m_PlayerCapture.AttachView(eye, m_ViewBlendSeconds);
                }

                npc.PlayAnimationSound(m_TearKey);
                TearTime = 0f;
                m_Phase.Value = NpcTearPhase.Tearing;

                float returnAt = Mathf.Max(0f, m_WindowSeconds - m_ViewReturnSeconds);
                await PlayUntilAsync(returnAt, token);

                if (eye != null)
                {
                    await ReturnViewAsync(eye, token);
                }

                await PlayUntilAsync(m_WindowSeconds, token);
                GiveKey();
            }
            catch (OperationCanceledException)
            {
                // Прервали (объект выключен): игрока отпускает finally.
            }
            finally
            {
                ReleasePlayer();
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

        // Конец разрыва: ключ остаётся, где был в руке, руки убираются, монстр мёртв, игрока отпускают - и окно подбора.
        private void GiveKey()
        {
            m_Key.transform.SetParent(null, true);
            m_Key.SetActive(true);
            m_Phase.Value = NpcTearPhase.Done;
            Target.FinishTear();
            ReleasePlayer();

            if (m_Key.TryGetComponent(out IInteraction pickup))
            {
                m_Interactor.InteractWith(pickup);
            }
            else
            {
                Debug.LogWarning($"[NPC] '{name}': на ключе '{m_Key.name}' нет подбора (IInteraction) - окно подбора не открыто.", this);
            }
        }

        private void ReleasePlayer()
        {
            if (!m_IsHoldingPlayer)
            {
                return;
            }

            m_IsHoldingPlayer = false;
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
        }
    }
}
