using System;
using Game.Scripts.Audio.Footsteps;
using Game.Scripts.Contracts;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.Player.External.Controllers
{
    /// <summary>
    /// Шум игрока для монстров (IPlayerNoise): каждый шаг (IPlayerSteps) слышно на расстоянии, которое зависит от того, как
    /// он сделан; у поверхности может быть свой шум (вода, FootstepSurfaceSO.TryGetNoise). Сам не решает, кто услышал, - это слух монстра (NpcHearing). Вешается на корень игрока.
    /// </summary>
    [JDIMonoController]
    public class PlayerNoiseController : MonoBehaviour, IPlayerNoise, ISequence
    {
        [Header("На каком расстоянии слышно, м (0 - не слышно)")]
        [Tooltip("Шаг бегом.")]
        [SerializeField, Min(0f)] private float m_SprintRadius = 8f;
        [Tooltip("Обычный шаг.")]
        [SerializeField, Min(0f)] private float m_WalkRadius;
        [Tooltip("Шаг вприсядку.")]
        [SerializeField, Min(0f)] private float m_CrouchRadius;
        [Tooltip("Приземление после прыжка или падения.")]
        [SerializeField, Min(0f)] private float m_LandingRadius;

        [Inject] private IPlayerSteps m_Steps;

        private readonly Subject<PlayerNoise> m_Made = new();
        private IDisposable m_Subscription;

        public Observable<PlayerNoise> Made => m_Made;

        public void MethodInit()
        {
        }

        public void MethodStart()
        {
            m_Subscription = m_Steps?.Stepped.Subscribe(OnStepped);
        }

        private void OnStepped(PlayerStep step)
        {
            if (step.Surface == null || !step.Surface.TryGetNoise(step.Gait, out float radius))
            {
                radius = GetRadius(step.Gait);
            }

            if (radius > 0f)
            {
                m_Made.OnNext(new PlayerNoise(step.Position, radius));
            }
        }

        private float GetRadius(PlayerGait gait)
        {
            switch (gait)
            {
                case PlayerGait.Sprint:
                    return m_SprintRadius;
                case PlayerGait.Crouch:
                    return m_CrouchRadius;
                case PlayerGait.Landing:
                    return m_LandingRadius;
                default:
                    return m_WalkRadius;
            }
        }

        private void OnDestroy()
        {
            m_Subscription?.Dispose();
            m_Made.Dispose();
        }
    }
}
