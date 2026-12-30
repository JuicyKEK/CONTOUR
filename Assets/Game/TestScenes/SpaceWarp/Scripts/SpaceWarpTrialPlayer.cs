using Game.Scripts.SpaceWarp.Data;
using Game.Scripts.SpaceWarp.View;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.TestScenes.SpaceWarp
{
    /// <summary>Игрок пробной сцены: WASD, мышь, Shift - бег, F - фонарь, 1-4 - наборы изгиба, F1 - подсказка, Esc - отпустить мышь.</summary>
    [RequireComponent(typeof(CharacterController))]
    public class SpaceWarpTrialPlayer : MonoBehaviour
    {
        [SerializeField] private SpaceWarpZone m_Zone;
        [SerializeField] private Camera m_Camera;
        [SerializeField] private Light m_Flashlight;
        [SerializeField] private GameObject m_Hint;

        [Header("Изгиб")]
        [Tooltip("Наборы на клавишах 1, 2, 3, 4.")]
        [SerializeField] private SpaceWarpProfile[] m_Profiles = { };
        [Tooltip("За сколько секунд один набор переходит в другой.")]
        [SerializeField, Min(0f)] private float m_BlendDuration = 3f;

        [Header("Ход, как у игрока игры")]
        [SerializeField, Min(0f)] private float m_WalkSpeed = 2.5f;
        [SerializeField, Min(0f)] private float m_RunSpeed = 5f;
        [SerializeField] private float m_Gravity = -15f;
        [Tooltip("Градусов поворота на точку движения мыши.")]
        [SerializeField, Min(0f)] private float m_MouseSensitivity = 0.1f;

        private const float MaxPitch = 85f;

        private CharacterController m_Controller;
        private float m_Yaw;
        private float m_Pitch;
        private float m_FallSpeed;

        public Camera Camera => m_Camera;
        public SpaceWarpZone Zone => m_Zone;

        /// <summary>Набор изгиба с клавиши: 1-4.</summary>
        public void SetProfile(int number, float duration)
        {
            if (number >= 1 && number <= m_Profiles.Length)
            {
                m_Zone.SetProfile(m_Profiles[number - 1], duration);
            }
        }

        public void SetFlashlight(bool isOn)
        {
            m_Flashlight.enabled = isOn;
        }

        /// <summary>Поставить игрока на пол в точку и повернуть взгляд. Наклон вверх - плюс.</summary>
        public void SetPose(Vector3 position, float yaw, float pitch)
        {
            m_Yaw = yaw;
            m_Pitch = pitch;
            transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            m_Camera.transform.localRotation = Quaternion.Euler(-pitch, 0f, 0f);
        }

        private void Awake()
        {
            m_Controller = GetComponent<CharacterController>();
            m_Yaw = transform.eulerAngles.y;
        }

        private void OnEnable()
        {
            SetCursor(true);
            m_Controller.enabled = true;
        }

        private void OnDisable()
        {
            SetCursor(false);
            m_Controller.enabled = false;
        }

        private void Update()
        {
            var keyboard = Keyboard.current;
            var mouse = Mouse.current;

            if (keyboard == null || mouse == null)
            {
                return;
            }

            if (keyboard.escapeKey.wasPressedThisFrame)
            {
                SetCursor(false);
            }
            else if (mouse.leftButton.wasPressedThisFrame)
            {
                SetCursor(true);
            }

            UpdateKeys(keyboard);

            if (Cursor.lockState == CursorLockMode.Locked)
            {
                var delta = mouse.delta.ReadValue() * m_MouseSensitivity;
                m_Yaw += delta.x;
                m_Pitch = Mathf.Clamp(m_Pitch + delta.y, -MaxPitch, MaxPitch);
                transform.rotation = Quaternion.Euler(0f, m_Yaw, 0f);
                m_Camera.transform.localRotation = Quaternion.Euler(-m_Pitch, 0f, 0f);
            }

            Move(keyboard);
        }

        private void UpdateKeys(Keyboard keyboard)
        {
            for (int i = 0; i < m_Profiles.Length && i < 9; i++)
            {
                if (keyboard[Key.Digit1 + i].wasPressedThisFrame)
                {
                    SetProfile(i + 1, m_BlendDuration);
                }
            }

            if (keyboard.fKey.wasPressedThisFrame)
            {
                SetFlashlight(!m_Flashlight.enabled);
            }

            if (keyboard.f1Key.wasPressedThisFrame)
            {
                m_Hint.SetActive(!m_Hint.activeSelf);
            }
        }

        private void Move(Keyboard keyboard)
        {
            var direction = new Vector3(
                (keyboard.dKey.isPressed ? 1f : 0f) - (keyboard.aKey.isPressed ? 1f : 0f),
                0f,
                (keyboard.wKey.isPressed ? 1f : 0f) - (keyboard.sKey.isPressed ? 1f : 0f));
            var velocity = transform.rotation * Vector3.ClampMagnitude(direction, 1f) * (keyboard.leftShiftKey.isPressed ? m_RunSpeed : m_WalkSpeed);
            m_FallSpeed = m_Controller.isGrounded ? -2f : m_FallSpeed + m_Gravity * Time.deltaTime;
            velocity.y = m_FallSpeed;
            m_Controller.Move(velocity * Time.deltaTime);
        }

        private static void SetCursor(bool isLocked)
        {
            Cursor.lockState = isLocked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !isLocked;
        }
    }
}
