using Game.Scripts.Basement.Controllers;
using Game.Scripts.Contracts;
using JuicyDI;
using JuicyDI.Attributes;
using UnityEngine;

namespace Game.Scripts.Basement.View
{
    /// <summary>
    /// Лёгкая тряска камеры, пока едет лифт (<see cref="LiftController"/>): сила - ход кабины. Тряска считается от времени
    /// игры, поэтому после переноса игрока в другую кабину она продолжается, а не начинается заново.
    /// </summary>
    [JDIMonoController]
    public class LiftShakeView : MonoBehaviour, IUpdateSequence
    {
        [SerializeField] private LiftController m_Lift;

        [Tooltip("Сдвиг камеры, м (x - вбок, y - вверх, z - вперёд).")]
        [SerializeField] private Vector3 m_Shift = new(0.003f, 0.006f, 0f);
        [Tooltip("Поворот камеры, градусы (x - наклон взгляда, y - влево-вправо, z - наклон головы).")]
        [SerializeField] private Vector3 m_Turn = new(0.12f, 0.05f, 0.2f);
        [Tooltip("Как часто трясёт, раз в секунду.")]
        [SerializeField, Min(0.1f)] private float m_Frequency = 6f;

        [Inject(IsOptional = true)] private IPlayerCameraOffset m_CameraOffset;

        private bool m_IsShaking;

        public void CustomUpdate()
        {
            float power = m_Lift.Power;

            if (power <= 0f || m_CameraOffset == null)
            {
                Stop();
                return;
            }

            m_IsShaking = true;
            float time = Time.time * m_Frequency;
            m_CameraOffset.PositionOffset = Vector3.Scale(GetNoise(time, 0f), m_Shift) * power;
            m_CameraOffset.RotationOffset = Vector3.Scale(GetNoise(time, 40f), m_Turn) * power;
        }

        private void Stop()
        {
            if (m_IsShaking)
            {
                m_IsShaking = false;
                m_CameraOffset.ResetOffset();
            }
        }

        private static Vector3 GetNoise(float time, float seed)
        {
            return new Vector3(GetNoiseAxis(time, seed), GetNoiseAxis(time, seed + 10f), GetNoiseAxis(time, seed + 20f));
        }

        private static float GetNoiseAxis(float time, float seed)
        {
            return Mathf.PerlinNoise(time, seed) * 2f - 1f;
        }
    }
}
