using AZE.AdvancedFirstPerson;
using Game.Scripts.Contracts;
using Game.Scripts.Hiding.Runtime.Data;
using Game.Scripts.Hiding.Runtime.Interfaces;
using Game.Scripts.Player.Runtime.Interfaces;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.Hiding.External.Controllers
{
    /// <summary>
    /// Игрок и шкафы-укрытия (BasementLocker): залезть по E, сидеть, вылезти по E; спрятан ли игрок (IPlayerHiding).
    /// Живёт отдельным объектом в сцене подвала (префаб Prefabs/LocationProbs/Basement/Mechanics/PlayerHiding), а не на
    /// игроке: игрок - в ядре (GameCore), его управление, камеру и поворот головы берёт через интерфейсы ядра, как
    /// кресло-каталка. Залезая и вылезая, игрок пойман (IPlayerCapture): вид переезжает в шкаф или из него, тело - следом,
    /// сквозь корпус шкафа. Внутри управление возвращено, но игрока держат невидимые стенки шкафа, а голову можно
    /// повернуть только немного. Спрятан - когда дверца за ним закрылась. Сцену выгрузили или объект выключили - всё
    /// возвращается: управление, камера, столкновения, взгляд.
    /// </summary>
    [JDIMonoController]
    public class PlayerHidingController : MonoBehaviour, IPlayerHiding, IPlayerHidingControl, ISequence, IUpdateSequence
    {
        private const float PlaceTolerance = 0.02f;
        private const float OutsideMargin = 0.05f;

        [Tooltip("Настройки шкафов: время залезания и вылезания, насколько крутить головой внутри.")]
        [SerializeField] private HidingLockerSettingsSO m_Settings;

        [Tooltip("Писать в консоль, когда игрок залез, вылез или его вытащили.")]
        [SerializeField] private bool m_LogChanges;

        [Header("Отладка")]
        [Tooltip("Только в Play: считать игрока спрятанным, как будто он в шкафу (монстры его не видят и не слышат).")]
        [SerializeField] private bool m_DebugHidden;

        [Inject(IsOptional = true)] private IPlayerCapture m_Capture;
        [Inject(IsOptional = true)] private IPlayerMoveController m_MoveController;
        [Inject(IsOptional = true)] private IPlayerLookControl m_Look;
        [Inject(IsOptional = true)] private IPlayerYawLimit m_YawLimit;

        private readonly ReactiveProperty<bool> m_IsHidden = new(false);
        private readonly Collider[] m_Overlaps = new Collider[16];
        private PlayerMovementStateMachine m_Player;
        private Transform m_View;
        private HidingStage m_Stage;
        private IHidingLocker m_Locker;
        private IHidingLockerBody m_Body;
        private IHidingLockerBody m_IgnoredBody;
        private float m_Time;
        private float m_EyeHeight;
        private float m_PullSeconds;
        private Vector3 m_PullFeet;
        private bool m_IsCapturing;
        private bool m_IsLookLimited;
        private bool m_IsWarned;

        private enum HidingStage
        {
            Outside,
            Entering,
            Closing,
            Inside,
            Exiting,
            Pulled
        }

        public ReadOnlyReactiveProperty<bool> IsHidden => m_IsHidden;
        public IHidingLocker Locker => m_Stage == HidingStage.Outside ? null : m_Locker;
        public bool IsMoving => m_Stage is HidingStage.Entering or HidingStage.Closing or HidingStage.Exiting or HidingStage.Pulled;

        private float EnterSeconds => m_Settings != null ? m_Settings.EnterSeconds : 0.7f;
        private float ExitSeconds => m_Settings != null ? m_Settings.ExitSeconds : 0.6f;

        public void MethodInit()
        {
            var view = new GameObject("LockerView");
            view.transform.SetParent(transform, false);
            m_View = view.transform;
        }

        public void MethodStart()
        {
            m_Player = m_MoveController as PlayerMovementStateMachine;
        }

        public void CustomUpdate()
        {
            if (m_IgnoredBody != null && m_Stage == HidingStage.Outside)
            {
                RestoreWhenOut();
            }

            switch (m_Stage)
            {
                case HidingStage.Entering:
                    m_Time += Time.deltaTime;

                    if (m_Time >= EnterSeconds)
                    {
                        FinishEnter();
                    }

                    break;
                case HidingStage.Closing:
                    if (IsOtherCapture())
                    {
                        PullOut();
                    }
                    else if (!IsAlive(m_Locker) || m_Body.IsDoorClosed)
                    {
                        m_Stage = HidingStage.Inside;
                        UpdateHidden();
                        Log("спрятался");
                    }

                    break;
                case HidingStage.Inside:
                    // Игрока поймал кто-то другой (сюжет, убийство) - шкаф его больше не держит.
                    if (IsOtherCapture() || !IsAlive(m_Locker))
                    {
                        PullOut();
                    }

                    break;
                case HidingStage.Exiting:
                    m_Time += Time.deltaTime;

                    if (m_Time >= ExitSeconds)
                    {
                        FinishExit();
                    }

                    break;
                case HidingStage.Pulled:
                    m_Time += Time.deltaTime;

                    if (m_Time >= m_PullSeconds)
                    {
                        FinishPull();
                    }

                    break;
            }
        }

        public void Toggle(IHidingLocker locker)
        {
            if (locker == null)
            {
                return;
            }

            if (m_Stage == HidingStage.Outside)
            {
                TryEnter(locker);
            }
            else if (m_Stage == HidingStage.Inside && locker == m_Locker && !locker.IsInspected)
            {
                StartExit();
            }
        }

        public void PullOut()
        {
            if (m_Stage == HidingStage.Outside)
            {
                return;
            }

            ClearLookLimit();

            if (IsAlive(m_Locker))
            {
                m_Body.SetWallsEnabled(false);
                m_Body.SetPlayerInside(false);
            }

            if (m_IsCapturing)
            {
                m_IsCapturing = false;
                m_Capture.Release();
            }

            // Корпус шкафа пропускает тело, пока оно не выйдет из шкафа (его вытаскивает монстр).
            m_Stage = HidingStage.Outside;
            m_Locker = null;
            m_Body = null;
            UpdateHidden();
            Log("вытащили из шкафа");
        }

        public void PullOut(Vector3 feet, Quaternion rotation, float seconds)
        {
            if (m_Stage is HidingStage.Outside or HidingStage.Pulled || !HasPlayer())
            {
                return;
            }

            if (IsOtherCapture())
            {
                PullOut();
                return;
            }

            ClearLookLimit();

            if (IsAlive(m_Locker))
            {
                m_Body.SetWallsEnabled(false);
            }

            // Тело пропускает корпус шкафа, пока не выйдет из него.
            if (m_IgnoredBody == null && m_Body != null)
            {
                SetIgnore(m_Body, true);
            }

            m_Stage = HidingStage.Pulled;
            m_Time = 0f;
            m_PullSeconds = Mathf.Max(0.05f, seconds);
            m_PullFeet = feet;
            UpdateHidden();

            var forward = rotation * Vector3.forward;
            forward.y = 0f;
            var look = forward.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(forward.normalized, Vector3.up) : m_View.rotation;
            m_View.SetPositionAndRotation(feet + Vector3.up * m_EyeHeight, look);

            if (!m_IsCapturing)
            {
                m_IsCapturing = true;
                m_Capture.Capture(null);
            }

            m_Capture.AttachView(m_View, m_PullSeconds);
            Log("вытаскивают из шкафа");
        }

        private void FinishPull()
        {
            HandOver(m_PullFeet, m_View.forward, false);

            if (IsAlive(m_Locker))
            {
                m_Body.SetPlayerInside(false);
            }

            m_Stage = HidingStage.Outside;
            m_Locker = null;
            m_Body = null;
            UpdateHidden();
            Log("вытащен из шкафа");
        }

        private void TryEnter(IHidingLocker locker)
        {
            if (!HasPlayer() || locker is not IHidingLockerBody body || locker.IsInspected || locker.IsPlayerUsing || m_Capture.IsCaptured)
            {
                return;
            }

            RestoreCollisions();
            m_Locker = locker;
            m_Body = body;
            m_Stage = HidingStage.Entering;
            m_Time = 0f;
            m_EyeHeight = Mathf.Max(0.5f, m_Player.CameraTransform.position.y - m_Player.transform.position.y);

            body.SetPlayerInside(true);
            SetIgnore(body, true);
            body.MoveDoorForPlayer(true);

            var pose = body.GetInsidePose(m_EyeHeight);
            m_View.SetPositionAndRotation(pose.position, pose.rotation);
            m_IsCapturing = true;
            m_Capture.Capture(null);
            m_Capture.AttachView(m_View, EnterSeconds);
            Log("залезает");
        }

        private void FinishEnter()
        {
            if (!IsAlive(m_Locker))
            {
                PullOut();
                return;
            }

            HandOver(m_Body.InsideFeet, m_View.forward, false);
            m_Body.SetWallsEnabled(true);
            m_Body.MoveDoorForPlayer(false);

            float side = m_Settings != null ? m_Settings.LookSide : 30f;
            m_YawLimit?.SetYawLimit(side, side);
            m_Look?.SetPitchLimit(m_Settings != null ? m_Settings.LookUp : 15f, m_Settings != null ? m_Settings.LookDown : 40f);
            m_IsLookLimited = true;
            m_Stage = HidingStage.Closing;
        }

        private void StartExit()
        {
            if (!HasPlayer() || m_Capture.IsCaptured)
            {
                return;
            }

            m_Stage = HidingStage.Exiting;
            m_Time = 0f;
            UpdateHidden();
            ClearLookLimit();
            m_Body.SetWallsEnabled(false);
            m_Body.MoveDoorForPlayer(true);

            var pose = m_Body.GetOutsidePose(m_EyeHeight);
            m_View.SetPositionAndRotation(pose.position, pose.rotation);
            m_IsCapturing = true;
            m_Capture.Capture(null);
            m_Capture.AttachView(m_View, ExitSeconds);
            Log("вылезает");
        }

        private void FinishExit()
        {
            HandOver(m_View.position, m_View.forward, true);

            if (IsAlive(m_Locker))
            {
                m_Body.MoveDoorForPlayer(false);
                m_Body.SetPlayerInside(false);
            }

            m_Stage = HidingStage.Outside;
            m_Locker = null;
            m_Body = null;
            UpdateHidden();
            Log("вылез");
        }

        // Тело - под вид (в шкафу - ровно на его пол), повёрнуто как вид, управление - игроку. Снаружи тело переносится только
        // по полу и только если там свободно.
        private void HandOver(Vector3 target, Vector3 forward, bool isOutside)
        {
            var body = m_Player.transform;
            var step = target - body.position;

            if (isOutside)
            {
                step.y = 0f;
            }

            if (step.sqrMagnitude > PlaceTolerance * PlaceTolerance && (!isOutside || IsBodyFree(body.position + step)))
            {
                body.position += step;
                Physics.SyncTransforms();
            }

            forward.y = 0f;

            if (forward.sqrMagnitude > 1e-6f)
            {
                body.rotation = Quaternion.LookRotation(forward.normalized, Vector3.up);
            }

            m_IsCapturing = false;
            m_Capture.Release();
            m_Look?.SetPitch(0f);
        }

        private bool IsBodyFree(Vector3 feet)
        {
            var controller = m_Player.Controller;
            float radius = controller.radius;
            var bottom = feet + Vector3.up * (radius + controller.stepOffset);
            var top = feet + Vector3.up * Mathf.Max(radius + controller.stepOffset, controller.height - radius);
            int count = Physics.OverlapCapsuleNonAlloc(bottom, top, radius, m_Overlaps, ~0, QueryTriggerInteraction.Ignore);

            for (int i = 0; i < count; i++)
            {
                var hit = m_Overlaps[i];

                if (hit != controller && !IsSolid(m_Body, hit))
                {
                    return false;
                }
            }

            return true;
        }

        // Тело вышло из шкафа (вылезло или его вытащили) - корпус снова твёрдый.
        private void RestoreWhenOut()
        {
            if (!IsAlive(m_IgnoredBody as IHidingLocker) || m_Player == null)
            {
                m_IgnoredBody = null;
                return;
            }

            var locker = ((IHidingLocker)m_IgnoredBody).Transform;
            var local = locker.InverseTransformPoint(m_Player.transform.position);
            var size = m_Settings != null ? m_Settings.Size : new Vector3(0.9f, 2.05f, 0.65f);
            float radius = m_Player.Controller.radius + OutsideMargin;

            if (local.z > size.z + radius || local.z < -radius || Mathf.Abs(local.x) > size.x * 0.5f + radius)
            {
                RestoreCollisions();
            }
        }

        private void SetIgnore(IHidingLockerBody body, bool isIgnored)
        {
            if (m_Player == null || m_Player.Controller == null)
            {
                m_IgnoredBody = null;
                return;
            }

            foreach (var solid in body.SolidColliders)
            {
                if (solid != null && solid.enabled && solid.gameObject.activeInHierarchy)
                {
                    Physics.IgnoreCollision(m_Player.Controller, solid, isIgnored);
                }
            }

            m_IgnoredBody = isIgnored ? body : null;
        }

        private void RestoreCollisions()
        {
            if (m_IgnoredBody != null && IsAlive(m_IgnoredBody as IHidingLocker) && m_Player != null)
            {
                SetIgnore(m_IgnoredBody, false);
            }

            m_IgnoredBody = null;
        }

        private void ClearLookLimit()
        {
            if (!m_IsLookLimited)
            {
                return;
            }

            m_IsLookLimited = false;
            m_YawLimit?.ClearYawLimit();
            m_Look?.ClearPitchLimit();
        }

        private void UpdateHidden()
        {
            m_IsHidden.Value = m_Stage == HidingStage.Inside || (m_DebugHidden && Application.isPlaying);
        }

        private bool HasPlayer()
        {
            if (m_Player != null && m_Capture != null)
            {
                return true;
            }

            if (!m_IsWarned)
            {
                m_IsWarned = true;
                Debug.LogWarning($"[Hiding] '{name}': на сцене нет игрока (ядро GameCore не загружено) - в шкаф не залезть.", this);
            }

            return false;
        }

        private bool IsOtherCapture()
        {
            return !m_IsCapturing && m_Capture != null && m_Capture.IsCaptured;
        }

        private static bool IsSolid(IHidingLockerBody body, Collider collider)
        {
            if (body == null)
            {
                return false;
            }

            foreach (var solid in body.SolidColliders)
            {
                if (solid == collider)
                {
                    return true;
                }
            }

            return false;
        }

        private static bool IsAlive(IHidingLocker locker)
        {
            return locker is Object unityObject && unityObject != null;
        }

        private static bool IsAliveObject(object target)
        {
            return target is Object unityObject ? unityObject != null : target != null;
        }

        private void Log(string what)
        {
            if (m_LogChanges)
            {
                Debug.Log($"[Hiding] Игрок {what}: {(m_Locker != null && IsAlive(m_Locker) ? m_Locker.Transform.name : "-")}", this);
            }
        }

        // Сцену выгрузили, объект выключили, игрока убили в шкафу - управление, камера, взгляд и столкновения возвращаются.
        private void Drop()
        {
            ClearLookLimit();

            if (IsAlive(m_Locker))
            {
                m_Body.SetWallsEnabled(false);
                m_Body.SetPlayerInside(false);
            }

            RestoreCollisions();

            if (m_IsCapturing)
            {
                m_IsCapturing = false;

                if (IsAliveObject(m_Capture))
                {
                    m_Capture.Release();
                }
            }

            m_Stage = HidingStage.Outside;
            m_Locker = null;
            m_Body = null;
            UpdateHidden();
        }

        private void OnValidate()
        {
            if (Application.isPlaying)
            {
                UpdateHidden();
            }
        }

        private void OnDisable()
        {
            Drop();
        }

        private void OnDestroy()
        {
            m_IsHidden.Dispose();
        }
    }
}
