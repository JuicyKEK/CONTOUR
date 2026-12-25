using Game.Scripts.Player.Runtime.Interfaces;
using JuicyDI.Attributes;
using UnityEngine;
using UnityEngine.InputSystem;

namespace AZE.AdvancedFirstPerson
{
    // Бин JuicyDI ради IPlayerYawLimit: пока держат E на объекте с удержанием, поворот влево-вправо ограничен -
    // и ради IPlayerLookControl: взглядом управляет объект, который игрок катит.
    [JDIMonoController]
    public class PlayerCameraController : MonoBehaviour, IPlayerYawLimit, IPlayerLookControl
    {
        [Header("Settings")]
        [Range(0f, 100f)] public float SensitivityX = 20f;
        [Range(0f, 100f)] public float SensitivityY = 15f;
        public float TopClamp = -90f;
        public float BottomClamp = 75f;

        [Header("References")]
        public Transform CameraTransform;
        [SerializeField] private PlayerInputHandler inputHandler;

        private float _cameraPitch = 0f;
        private bool _cameraActive = true;

        private bool _isYawLimited;
        private float _yawLimitCenter;
        private float _yawLimitLeft;
        private float _yawLimitRight;

        private bool _isPitchLimited;
        private float _pitchLimitUp;
        private float _pitchLimitDown;

        private void Awake()
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        private void LateUpdate()
        {
            HandleRotation();
            ClampYaw();
        }

        private void HandleRotation()
        {
            if (!_cameraActive)
            {
                return;
            }

            Vector2 lookInput = inputHandler.LookInput;
            if (lookInput.sqrMagnitude < 0.0001f) return;

            var device = inputHandler.GetLookDevice;

            float multiplier = 1.0f;

            if (device is Mouse)
            {
                multiplier = 0.01f;
            }
            else if (device is Gamepad)
            {
                multiplier = Time.deltaTime;
            }
            else
            {
                multiplier = Time.deltaTime;
            }

            float yaw = lookInput.x * SensitivityX * multiplier;
            transform.Rotate(Vector3.up * yaw);

            float pitch = lookInput.y * SensitivityY * multiplier;
            _cameraPitch -= pitch;
            ApplyPitch();
        }

        private void ApplyPitch()
        {
            // Вверх наклон меньше нуля, вниз - больше.
            float top = _isPitchLimited ? Mathf.Max(TopClamp, -_pitchLimitUp) : TopClamp;
            float bottom = _isPitchLimited ? Mathf.Min(BottomClamp, _pitchLimitDown) : BottomClamp;
            _cameraPitch = Mathf.Clamp(_cameraPitch, top, bottom);

            CameraTransform.localRotation = Quaternion.Euler(_cameraPitch, 0f, 0f);
        }

        public void SetCameraActive(bool active)
        {
            _cameraActive = active;
        }

        public void SetYawLimit(float left, float right)
        {
            _isYawLimited = true;
            _yawLimitCenter = transform.eulerAngles.y;
            _yawLimitLeft = Mathf.Max(0f, left);
            _yawLimitRight = Mathf.Max(0f, right);
        }

        public void ClearYawLimit()
        {
            _isYawLimited = false;
        }

        public void SetPitch(float pitch)
        {
            _cameraPitch = pitch;
            ApplyPitch();
        }

        public void SetPitchLimit(float up, float down)
        {
            _isPitchLimited = true;
            _pitchLimitUp = Mathf.Max(0f, up);
            _pitchLimitDown = Mathf.Max(0f, down);
        }

        public void ClearPitchLimit()
        {
            _isPitchLimited = false;
        }

        public void TurnBody(float yaw)
        {
            transform.Rotate(Vector3.up * yaw);
            _yawLimitCenter = Mathf.Repeat(_yawLimitCenter + yaw, 360f);
        }

        // Повернулся дальше разрешённого - возвращаем на границу (вправо угол растёт, влево - уменьшается).
        private void ClampYaw()
        {
            if (!_isYawLimited)
            {
                return;
            }

            Vector3 angles = transform.eulerAngles;
            float offset = Mathf.DeltaAngle(_yawLimitCenter, angles.y);
            float clamped = Mathf.Clamp(offset, -_yawLimitLeft, _yawLimitRight);

            if (!Mathf.Approximately(offset, clamped))
            {
                angles.y = _yawLimitCenter + clamped;
                transform.eulerAngles = angles;
            }
        }
    }
}
