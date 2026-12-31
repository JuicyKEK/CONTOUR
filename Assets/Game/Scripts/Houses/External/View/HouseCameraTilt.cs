using Unity.Cinemachine;
using UnityEngine;

namespace Game.Scripts.Houses.View
{
    /// <summary>
    /// Наклоняет готовый кадр камеры Cinemachine в осях мира. Добавляется на камеру игрока на время локации
    /// (HouseCameraTiltView) - в префабе игрока его нет.
    /// </summary>
    public class HouseCameraTilt : CinemachineExtension
    {
        public Quaternion Tilt { get; set; } = Quaternion.identity;

        protected override void PostPipelineStageCallback(CinemachineVirtualCameraBase vcam, CinemachineCore.Stage stage,
            ref CameraState state, float deltaTime)
        {
            if (stage != CinemachineCore.Stage.Finalize)
            {
                return;
            }

            var raw = state.RawOrientation;
            state.OrientationCorrection = Quaternion.Inverse(raw) * Tilt * raw * state.OrientationCorrection;
        }
    }
}
