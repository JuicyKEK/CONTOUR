using System;
using Game.Scripts.Audio.Footsteps;
using Game.Scripts.Basement.Runtime.Core;
using Game.Scripts.Basement.Runtime.Data;
using Game.Scripts.Basement.Runtime.Interfaces;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.Basement.Controllers
{
    /// <summary>
    /// Вода на полу подвала. Один объект на сцену: его высота - высота поверхности. Каждый шаг игрока в воду (IPlayerSteps),
    /// кроме шага вприсядку, пускает круг, бег и приземление ещё и брызги; монстры сообщают о своих шагах сами
    /// (WaterStepsView). Круги рисует шейдер BasementWater на всех плоскостях воды сразу. Что шаги по воде громкие и далеко
    /// слышны, задаёт поверхность FootstepSurface_Water на полу.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(125)]
    public class WaterSurfaceController : MonoBehaviour, IWaterSurface, ISequence, IUpdateSequence
    {
        [Serializable]
        private struct GaitSplash
        {
            [Tooltip("Сила круга (1 - обычный шаг, 0 - круга нет).")]
            [Min(0f)] public float Ring;

            [Tooltip("Сколько брызг.")]
            [Min(0)] public int Splash;
        }

        [Header("Круги")]
        [SerializeField] private WaterRingSettings m_Rings = new();

        [Header("Шаги игрока")]
        [SerializeField] private GaitSplash m_Walk = new() { Ring = 1f, Splash = 4 };
        [SerializeField] private GaitSplash m_Sprint = new() { Ring = 1.6f, Splash = 16 };
        [Tooltip("Вприсядку кругов нет.")]
        [SerializeField] private GaitSplash m_Crouch;
        [Tooltip("Приземление после прыжка или падения.")]
        [SerializeField] private GaitSplash m_Landing = new() { Ring = 2.2f, Splash = 30 };

        [Tooltip("Насколько впереди игрока ступает нога, м: круг рождается там, а не под серединой тела.")]
        [SerializeField, Min(0f)] private float m_FootAhead = 0.35f;
        [Tooltip("Насколько в стороне от линии хода ступает нога, м. Ноги чередуются.")]
        [SerializeField, Min(0f)] private float m_FootSide = 0.1f;

        [Header("Брызги")]
        [Tooltip("Одна система частиц на всю воду: сама не играет, капли выпускает шаг. Необязательно.")]
        [SerializeField] private ParticleSystem m_SplashParticles;

        // В сцене без игрока шагов нет.
        [Inject(IsOptional = true)] private IPlayerSteps m_PlayerSteps;

        private WaterRings m_WaterRings;
        private IDisposable m_Subscription;
        private Camera m_Camera;
        private Vector3 m_LastStep;
        private bool m_IsLeftFoot;

        public float Level => transform.position.y;

        /// <summary>Сколько кругов сейчас на воде (для отладки и проверок).</summary>
        public int RingCount => m_WaterRings?.Count ?? 0;

        public void MethodInit()
        {
            m_WaterRings = new WaterRings(m_Rings);
            m_WaterRings.Clear();
        }

        public void MethodStart()
        {
            m_Subscription = m_PlayerSteps?.Stepped.Subscribe(OnPlayerStepped);
        }

        public void CustomUpdate()
        {
            m_WaterRings.Update(Time.deltaTime);
        }

        public void Step(Vector3 position, float strength, int splash)
        {
            if (m_WaterRings == null || position.y > Level || !IsNearCamera(position))
            {
                return;
            }

            if (strength > 0f)
            {
                m_WaterRings.Add(position, strength);
            }

            if (splash > 0 && m_SplashParticles != null)
            {
                position.y = Level;
                var emit = new ParticleSystem.EmitParams { position = position, applyShapeToPosition = true };
                m_SplashParticles.Emit(emit, splash);
            }
        }

        private void OnPlayerStepped(PlayerStep step)
        {
            var splash = step.Gait switch
            {
                PlayerGait.Sprint => m_Sprint,
                PlayerGait.Crouch => m_Crouch,
                PlayerGait.Landing => m_Landing,
                _ => m_Walk
            };

            Step(GetFootPosition(step), splash.Ring, splash.Splash);
        }

        /// <summary>Где ступила нога: впереди тела по ходу и чуть в стороне. Ход виден по прошлому шагу.</summary>
        private Vector3 GetFootPosition(PlayerStep step)
        {
            var stride = step.Position - m_LastStep;
            stride.y = 0f;
            m_LastStep = step.Position;
            m_IsLeftFoot = !m_IsLeftFoot;

            // Стоял, перенесён в другое место или приземлился: хода нет, круг под ногами.
            if (step.Gait == PlayerGait.Landing || stride.sqrMagnitude < 0.04f || stride.sqrMagnitude > 9f)
            {
                return step.Position;
            }

            var direction = stride.normalized;
            var side = new Vector3(-direction.z, 0f, direction.x) * (m_IsLeftFoot ? m_FootSide : -m_FootSide);
            return step.Position + direction * m_FootAhead + side;
        }

        private bool IsNearCamera(Vector3 position)
        {
            if (m_Camera == null)
            {
                m_Camera = Camera.main;
            }

            return m_Camera == null ||
                   (m_Camera.transform.position - position).sqrMagnitude <= m_Rings.MaxDistance * m_Rings.MaxDistance;
        }

        private void OnDestroy()
        {
            m_Subscription?.Dispose();
            m_WaterRings?.Clear();
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.2f, 0.6f, 1f, 0.6f);
            Gizmos.DrawWireCube(transform.position, new Vector3(2f, 0f, 2f));
        }
    }
}
