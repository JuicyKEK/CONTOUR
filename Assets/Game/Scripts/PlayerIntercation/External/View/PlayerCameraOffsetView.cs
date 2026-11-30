using Game.Scripts.Player.Runtime.Interfaces;
using JuicyDI.Attributes;
using Unity.Cinemachine;
using UnityEngine;

namespace Game.Scripts.Player.View
{
    /// <summary>
    /// Смещение камеры игрока поверх обычного взгляда (IPlayerCameraOffset): поворот ложится в CinemachineRecomposer
    /// (Tilt, Pan, Dutch), сдвиг - в CinemachineCameraOffset камеры от первого лица. Оба стоят на стадии Aim: управление
    /// камерой (PlayerCameraController) и покачивание (шум Cinemachine) остаются как были, камера убийства - своя.
    /// Сама ничего не анимирует - анимацию задаёт компонент на объекте взаимодействия.
    /// </summary>
    [JDIMonoController]
    public class PlayerCameraOffsetView : MonoBehaviour, IPlayerCameraOffset
    {
        [Tooltip("CinemachineRecomposer на камере от первого лица (ApplyAfter = Aim).")]
        [SerializeField] private CinemachineRecomposer m_Recomposer;

        [Tooltip("CinemachineCameraOffset на камере от первого лица (ApplyAfter = Aim).")]
        [SerializeField] private CinemachineCameraOffset m_CameraOffset;

        private Vector3 m_RotationOffset;
        private Vector3 m_PositionOffset;

        public Vector3 RotationOffset
        {
            get => m_RotationOffset;
            set
            {
                m_RotationOffset = value;
                m_Recomposer.Tilt = value.x;
                m_Recomposer.Pan = value.y;
                m_Recomposer.Dutch = value.z;
            }
        }

        public Vector3 PositionOffset
        {
            get => m_PositionOffset;
            set
            {
                m_PositionOffset = value;
                m_CameraOffset.Offset = value;
            }
        }

        public void ResetOffset()
        {
            RotationOffset = Vector3.zero;
            PositionOffset = Vector3.zero;
        }
    }
}
