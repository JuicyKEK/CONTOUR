using System;
using System.Threading;
using AZE.AdvancedFirstPerson;
using Cysharp.Threading.Tasks;
using Game.Scripts.HandsBouquet.Core;
using Game.Scripts.HandsBouquet.View;
using Game.Scripts.ItemInspection;
using Game.Scripts.NPC.Runtime.Core;
using Game.Scripts.Pickup;
using Game.Scripts.Player.External.Controllers;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.HandsBouquet.Controllers
{
    /// <summary>
    /// Букет из рук манекенов: в инвентарь не попадает. Игрок берёт его в окно осмотра - и дальше окно ведёт букет
    /// (<see cref="IItemInspectionTakeover"/>): подбирается к лицу и хватает игрока за шею, начинается виньетка. Окно
    /// закрывается, игрок падает на спину и задыхается, виньетка идёт дальше; в самом узком месте букет отпускает его,
    /// соскакивает на руки и убегает. Игрок встаёт, управление возвращается, букет исчезает насовсем (IsPickedUp - для
    /// PickupStateSaver).
    ///
    /// Здесь - порядок сцены и когда она кончается; куда букет бежит, решает <see cref="HandsBouquetRun"/>. Движение букета,
    /// глаз и тела игрока - HandsBouquetMotionView, палец на игрока, пока букет не взят, -
    /// HandsBouquetPointView, звуки - HandsBouquetSoundView. Управление отбирает и камеру ведёт IPlayerCapture, как при
    /// захвате монстром: пока игрока держат, монстры его не трогают.
    ///
    /// Вешается на корень букета рядом с InspectOnFirstPickup (взаимодействие - InteractionEvent: InventoryPickup не нужен,
    /// в инвентарь букет не идёт) и PickupAnimationView (у того клип осмотра - Grab, Inspection
    /// Loop From - не меньше его длины: последний кадр держится). Времена ниже - из info.json аниматора.
    /// </summary>
    [JDIMonoController]
    [DisallowMultipleComponent]
    public class HandsBouquetController : MonoBehaviour, IHandsBouquetScene, IItemInspectionTakeover, IPickupObject
    {
        [Inject] private IPlayerCapture m_PlayerCapture;
        [Inject] private IPlayerThrow m_PlayerThrow;
        [Inject] private IPlayerMoveController m_PlayerMoveController;

        [SerializeField] private HandsBouquetMotionView m_Motion;

        [Header("Окно осмотра, секунды клипа Grab")]
        [Tooltip("Когда букет начинает приближаться к игроку.")]
        [SerializeField, Min(0f)] private float m_ApproachFrom = 1.2f;
        [Tooltip("Когда он уже у лица.")]
        [SerializeField, Min(0f)] private float m_ApproachTo = 3.8f;
        [Tooltip("Когда руки хватают за шею: с этой секунды идёт виньетка, гаснут подпись и кнопки, а к концу клипа - размытие.")]
        [SerializeField, Min(0f)] private float m_NeckAt = 3.8f;
        [Tooltip("За сколько секунд гаснут подпись и кнопки.")]
        [SerializeField, Min(0f)] private float m_CaptionFadeDuration = 0.25f;
        [Tooltip("За сколько секунд картинка окна растворяется в мире, когда окно закрылось.")]
        [SerializeField, Min(0f)] private float m_SeamDuration = 0.16f;

        [Header("Удушье, секунды клипа Strangle")]
        [Tooltip("Виньетка, с Neck At до конца клипа Strangle. По горизонтали - секунды от начала Strangle; меньше 0 - ещё окно " +
                 "осмотра, сколько осталось до конца клипа Grab. По вертикали - насколько сузилась (1 - экран чёрный). Уже " +
                 "всего - когда букет отпускает игрока; к концу клипа - 0.")]
        [SerializeField] private AnimationCurve m_Vignette = new(new Keyframe(-1.05f, 0f), new Keyframe(-0.9f, 0.4f), new Keyframe(4f, 0.6f),
            new Keyframe(6.2f, 0.88f), new Keyframe(7.4f, 0.25f), new Keyframe(8.6f, 0f));

        [Header("Побег")]
        [Tooltip("Через сколько секунд после того, как букет побежал, игрок начинает вставать. За сколько встаёт - Get Up " +
                 "Duration у PlayerThrowController.")]
        [SerializeField, Min(0f)] private float m_GetUpDelay = 0.8f;

        private readonly ReactiveProperty<HandsBouquetPhase> m_Phase = new(HandsBouquetPhase.Lying);
        private readonly ReactiveProperty<bool> m_IsPickedUp = new(false);
        // Есть с начала виньетки (ещё в окне) и до конца сцены.
        private CancellationTokenSource m_Cancellation;
        private bool m_IsHoldingPlayer;
        // Секунды от начала Strangle; в окне осмотра - меньше 0.
        private float m_VignetteTime;

        // Окно осмотра, пока оно открыто.
        private IItemInspectionStage m_Stage;
        private Transform m_EyesCopy;
        private float m_GrabDuration;
        private bool m_IsApproaching;
        private bool m_IsFadingOut;
        private HandsBouquetSeam m_Seam;
        // Где глаза игрока, пока открыто окно.
        private Pose m_View;

        public ReadOnlyReactiveProperty<HandsBouquetPhase> Phase => m_Phase;
        public ReadOnlyReactiveProperty<bool> IsPickedUp => m_IsPickedUp;
        public float PhaseTime { get; private set; }

        private PlayerMovementStateMachine PlayerMovement => m_PlayerMoveController as PlayerMovementStateMachine;

        #region Окно осмотра

        public bool TryTakeOver(IItemInspectionStage stage)
        {
            if (m_Phase.Value != HandsBouquetPhase.Lying || m_Motion == null || !m_Motion.IsReady)
            {
                return false;
            }

            if (m_PlayerCapture == null || m_PlayerCapture.IsCaptured || PlayerMovement == null || PlayerMovement.CameraTransform == null)
            {
                Debug.LogWarning($"[{nameof(HandsBouquetController)}] {name}: игрока нельзя схватить (его уже держат или на сцене нет " +
                                 "его управления) - букет осматривается как обычный предмет.", this);
                return false;
            }

            m_EyesCopy = stage.FindCopy(m_Motion.PlayerEyes);

            if (m_EyesCopy == null || !TryGetComponent(out IItemInspectionAnimationSource animationSource))
            {
                Debug.LogWarning($"[{nameof(HandsBouquetController)}] {name}: у PickupAnimationView не назначен клип осмотра (Grab) - " +
                                 "букет осматривается как обычный предмет.", this);
                return false;
            }

            m_Stage = stage;
            m_GrabDuration = animationSource.InspectionClip.length;
            m_IsApproaching = false;
            m_IsFadingOut = false;
            m_View = new Pose(stage.Camera.transform.position, stage.Camera.transform.rotation);
            // Лицом к игроку, с какой бы стороны букет ни взяли.
            stage.SetViewRotation(m_Motion.FacingRotation);
            SetPhase(HandsBouquetPhase.Grab);
            return true;
        }

        public bool UpdateTakeover()
        {
            float time = m_Stage.ClipTime;
            PhaseTime = time;
            m_VignetteTime = Mathf.Min(time - m_GrabDuration, 0f);

            if (time >= m_ApproachFrom)
            {
                if (!m_IsApproaching)
                {
                    m_IsApproaching = true;
                    m_Motion.BeginApproach(m_View, m_Stage.Item, m_EyesCopy);
                }

                m_Motion.ShowApproach(Mathf.InverseLerp(m_ApproachFrom, Mathf.Min(m_ApproachTo, m_GrabDuration), time));
            }

            if (!m_IsFadingOut && time >= m_NeckAt)
            {
                m_IsFadingOut = true;
                m_Stage.FadeOut(m_CaptionFadeDuration, Mathf.Max(0f, m_GrabDuration - time));
                StartVignette();
            }

            if (time < m_GrabDuration - 0.01f)
            {
                return true;
            }

            // Окно закрывается, когда снят его последний кадр.
            if (m_Seam == null)
            {
                m_Seam = new HandsBouquetSeam();
                m_Seam.CaptureAsync(this, destroyCancellationToken).Forget();
            }

            return !m_Seam.IsCaptured;
        }

        public void OnTakeoverEnded(bool isCompleted)
        {
            m_Stage = null;
            m_EyesCopy = null;

            if (!isCompleted)
            {
                CancelScene();
                m_Seam?.Dispose();
                m_Seam = null;
                SetPhase(HandsBouquetPhase.Lying);
                return;
            }

            // Neck At позже конца клипа Grab: в окне виньетка не началась.
            if (m_Cancellation == null)
            {
                StartVignette();
            }

            PlaySceneAsync(m_Cancellation.Token).Forget();
        }

        /// <summary>
        /// Виньетка одна на окно и удушье: идёт без перерыва до конца клипа Strangle. Прервали - её слой убирается сам.
        /// </summary>
        private void StartVignette()
        {
            m_Cancellation = new CancellationTokenSource();
            NpcScreenFade.PlayDarknessAsync(null, m_Vignette, m_Motion.StrangleDuration, () => m_VignetteTime, m_Cancellation.Token).Forget();
        }

        #endregion

        #region Сцена после окна

        private async UniTaskVoid PlaySceneAsync(CancellationToken token)
        {
            try
            {
                m_IsHoldingPlayer = true;
                m_PlayerCapture.Capture(null);
                var player = PlayerMovement.transform;
                var surroundings = new HandsBouquetSurroundings(player, transform);
                m_Motion.Begin(m_View, player.position.y, surroundings);
                m_PlayerCapture.AttachView(m_Motion.Eyes);
                m_Seam?.DissolveAsync(m_SeamDuration, token).Forget();
                SetPhase(HandsBouquetPhase.Strangle);
                await StrangleAsync(token);

                SetPhase(HandsBouquetPhase.Run);
                await UniTask.WhenAll(RunAsync(surroundings, token), GetUpAsync(token));

                m_IsPickedUp.Value = true;
                Destroy(gameObject);
            }
            catch (OperationCanceledException)
            {
                // Прервали: игроку всё уже вернул OnDisable.
            }
            finally
            {
                StopScene();
            }
        }

        private async UniTask StrangleAsync(CancellationToken token)
        {
            float duration = m_Motion.StrangleDuration;
            float time = 0f;

            while (time < duration)
            {
                await UniTask.Yield(PlayerLoopTiming.Update, token);
                time = Mathf.Min(time + Time.deltaTime, duration);
                PhaseTime = time;
                m_VignetteTime = time;
                m_Motion.ShowStrangle(time);
            }
        }

        private async UniTask RunAsync(HandsBouquetSurroundings surroundings, CancellationToken token)
        {
            var start = m_Motion.BeginRun();
            var run = new HandsBouquetRun(surroundings, m_Motion.RunSettings, start.position, start.rotation.eulerAngles.y);
            m_Motion.ShowRun(run.Position, run.Heading, run.ClipTime);

            do
            {
                await UniTask.Yield(PlayerLoopTiming.Update, token);
                PhaseTime += Time.deltaTime;
                run.Step(Time.deltaTime);
                m_Motion.ShowRun(run.Position, run.Heading, run.ClipTime);
            }
            while (!run.IsFinished(Camera.main, m_Motion.GetBounds()));

            m_Motion.Hide();
            SetPhase(HandsBouquetPhase.Gone);
        }

        private async UniTask GetUpAsync(CancellationToken token)
        {
            await UniTask.Delay(TimeSpan.FromSeconds(m_GetUpDelay), cancellationToken: token);

            m_Motion.BeginGetUp(PlayerMovement.transform, PlayerMovement.CameraTransform);
            float duration = m_PlayerThrow.GetUpDuration;
            float time = 0f;

            while (time < duration)
            {
                await UniTask.Yield(PlayerLoopTiming.Update, token);
                time += Time.deltaTime;
                m_Motion.ShowGetUp(Mathf.Clamp01(time / duration));
            }

            ReleasePlayer();
        }

        private void CancelScene()
        {
            m_Cancellation?.Cancel();
            m_Cancellation?.Dispose();
            m_Cancellation = null;
        }

        private void StopScene()
        {
            ReleasePlayer();
            m_Seam?.Dispose();
            m_Seam = null;

            if (m_Motion != null)
            {
                m_Motion.End();
            }
        }

        private void ReleasePlayer()
        {
            if (!m_IsHoldingPlayer)
            {
                return;
            }

            m_IsHoldingPlayer = false;

            // Игрока могли уже удалить вместе со сценой.
            if (m_PlayerCapture is Component capture && capture != null)
            {
                m_PlayerCapture.Release();
            }
        }

        private void SetPhase(HandsBouquetPhase phase)
        {
            PhaseTime = 0f;
            m_Phase.Value = phase;
        }

        private void OnDisable()
        {
            if (m_Cancellation == null)
            {
                return;
            }

            CancelScene();

            // Окно ещё открыто: оно увидит, что букет выключен, и закроется само (OnTakeoverEnded).
            if (m_Stage != null)
            {
                return;
            }

            StopScene();

            // Букет выключили посреди сцены (например, вместе с этажом): лежать на старом месте он уже не будет.
            if (!m_IsPickedUp.Value)
            {
                Destroy(gameObject);
            }
        }

        private void OnDestroy()
        {
            m_Phase.Dispose();
            m_IsPickedUp.Dispose();
        }

        #endregion
    }
}
