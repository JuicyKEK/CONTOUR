using System;
using Game.Scripts.Audio.Footsteps;
using Game.Scripts.Basement.Runtime.Core;
using Game.Scripts.Basement.Runtime.Data;
using Game.Scripts.Basement.Runtime.Interfaces;
using Game.Scripts.Contracts;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.Basement.Controllers
{
    /// <summary>
    /// Вода на полу подвала. Один объект на сцену: его высота - высота поверхности. Как она отвечает на движение, выбирает
    /// Motion: живая вода вокруг игрока (LiveWater: тело толкает её, волны отражаются от стен) или прежние круги (WaterRings).
    /// Шаг игрока (IPlayerSteps) - удар по воде, бег и приземление ещё и брызги; монстры сообщают о себе сами
    /// (WaterStepsView): рядом с игроком толкают воду телом, как он, вдали от него их шаги - слабые неровные круги. Воду рисует шейдер BasementWater на всех плоскостях сразу. Что шаги
    /// по воде громкие и далеко слышны, задаёт поверхность FootstepSurface_Water на полу.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(125)]
    public class WaterSurfaceController : MonoBehaviour, IWaterSurface, IWaterBodies, ISequence, IUpdateSequence
    {
        [Serializable]
        private struct GaitSplash
        {
            [Tooltip("Сила удара по воде или круга (1 - обычный шаг, 0 - нет).")]
            [Min(0f)] public float Ring;

            [Tooltip("Сколько брызг.")]
            [Min(0)] public int Splash;
        }

        // Место монстра в расчёте: освобождается, когда он ушёл далеко или замолчал.
        private sealed class Wader
        {
            public Transform Body;
            public LiveWaterWalker Walker;
            public int LastFrame;
        }

        // Круг там, куда расчёт не достаёт: слабее, чем в прежнем виде воды.
        private const float FarRing = 0.5f;

        [Header("Живая вода")]
        [Tooltip("Live - живая вода, Rings - прежние круги. Можно переключать во время игры.")]
        [SerializeField] private WaterMotion m_Motion = WaterMotion.Live;
        [Tooltip("WaterFlow.compute. Пусто или видеокарта не умеет - останутся круги.")]
        [SerializeField] private ComputeShader m_FlowShader;
        [SerializeField] private LiveWaterSettings m_LiveWater = new();

        [Header("Круги")]
        [SerializeField] private WaterRingSettings m_Rings = new();

        [Header("Шаги игрока")]
        [SerializeField] private GaitSplash m_Walk = new() { Ring = 1f, Splash = 4 };
        [SerializeField] private GaitSplash m_Sprint = new() { Ring = 1.6f, Splash = 16 };
        [SerializeField] private GaitSplash m_Crouch;
        [Tooltip("Приземление после прыжка или падения.")]
        [SerializeField] private GaitSplash m_Landing = new() { Ring = 2.2f, Splash = 30 };

        [Tooltip("Только для Rings: насколько впереди игрока рождается круг, м.")]
        [SerializeField, Min(0f)] private float m_FootAhead = 0.35f;
        [Tooltip("Только для Rings: насколько в стороне от линии хода рождается круг, м. Ноги чередуются.")]
        [SerializeField, Min(0f)] private float m_FootSide = 0.1f;

        [Header("Брызги")]
        [Tooltip("Одна система частиц на всю воду: сама не играет, капли выпускает шаг. Необязательно.")]
        [SerializeField] private ParticleSystem m_SplashParticles;

        // В сцене без игрока шагов нет.
        [Inject(IsOptional = true)] private IPlayerSteps m_PlayerSteps;
        [Inject(IsOptional = true)] private IPlayerLocator m_PlayerLocator;

        private LiveWater m_Water;
        private LiveWaterWalker m_Walker;
        private Wader[] m_Waders;
        private WaterRings m_WaterRings;
        private IDisposable m_Subscription;
        private Camera m_Camera;
        private Vector3 m_LastStep;
        private bool m_IsLeftFoot;

        public float Level => transform.position.y;

        /// <summary>Сколько кругов сейчас на воде (для отладки и проверок).</summary>
        public int RingCount => m_WaterRings?.Count ?? 0;

        /// <summary>Живая вода включена и сейчас считается (для отладки и проверок).</summary>
        public bool IsMoving => IsLive && m_Water.IsMoving;

        private bool IsLive => m_Motion == WaterMotion.Live && m_Water != null;

        public void MethodInit()
        {
            m_WaterRings = new WaterRings(m_Rings);
            m_WaterRings.Clear();

            if (m_FlowShader != null && LiveWater.IsSupported)
            {
                m_Water = new LiveWater(m_LiveWater, m_FlowShader);
                m_Walker = new LiveWaterWalker(m_LiveWater, m_Water);
                m_Waders = new Wader[LiveWater.BodyCapacity - 1];

                for (int i = 0; i < m_Waders.Length; i++)
                {
                    m_Waders[i] = new Wader { Walker = new LiveWaterWalker(m_LiveWater, m_Water, i + 1, true) };
                }

                m_Water.Prepare(transform.position);
            }
        }

        public void MethodStart()
        {
            m_Subscription = m_PlayerSteps?.Stepped.Subscribe(OnPlayerStepped);
        }

        public void CustomUpdate()
        {
            m_WaterRings.IsBroken = IsLive;
            m_WaterRings.Update(Time.deltaTime);

            if (!IsLive || !isActiveAndEnabled)
            {
                m_Water?.Hide();
                m_Walker?.Forget();
                return;
            }

            var player = m_PlayerLocator?.PlayerTransform;

            if (player == null || Time.deltaTime <= 0f)
            {
                return;
            }

            m_Walker.Update(player, Level, Time.deltaTime);
            UpdateWaders();
            m_Water.Update(player.position, Level, Time.deltaTime);
        }

        public void Wade(Transform body)
        {
            var player = IsLive ? m_PlayerLocator?.PlayerTransform : null;

            if (player == null || body.position.y > Level || !LiveWater.IsInWindow(body.position, player.position))
            {
                return;
            }

            Wader free = null;

            foreach (var wader in m_Waders)
            {
                if (wader.Body == body)
                {
                    wader.LastFrame = Time.frameCount;
                    return;
                }

                if (wader.Body == null)
                {
                    free ??= wader;
                }
            }

            if (free != null)
            {
                free.Body = body;
                free.LastFrame = Time.frameCount;
                free.Walker.Forget();
            }
        }

        public void Step(Vector3 position, float strength, int splash)
        {
            if (m_WaterRings == null || position.y > Level || !IsNearCamera(position))
            {
                return;
            }

            if (strength > 0f)
            {
                var player = IsLive ? m_PlayerLocator?.PlayerTransform : null;

                if (player != null && LiveWater.IsInWindow(position, player.position))
                {
                    m_Water.Hit(new Vector2(position.x, position.z), strength, UnityEngine.Random.Range(0.1f, 0.17f));
                }
                else
                {
                    m_WaterRings.Add(position, IsLive ? strength * FarRing : strength);
                }
            }

            EmitSplash(position, splash);
        }

        private void UpdateWaders()
        {
            foreach (var wader in m_Waders)
            {
                // Монстр сообщает о себе после воды, поэтому отметка всегда с прошлого кадра.
                if (wader.Body == null || Time.frameCount - wader.LastFrame > 1)
                {
                    wader.Body = null;
                    continue;
                }

                wader.Walker.Update(wader.Body, Level, Time.deltaTime);
            }
        }

        private void EmitSplash(Vector3 position, int splash)
        {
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

            if (!IsLive)
            {
                Step(GetFootPosition(step), splash.Ring, splash.Splash);
                return;
            }

            if (step.Position.y > Level)
            {
                return;
            }

            // Вода и брызги - от самой стопы, а не впереди неё.
            var foot = m_Walker.StepPoint;
            m_Walker.Plant(step.Gait, splash.Ring);
            EmitSplash(step.Gait == PlayerGait.Landing ? step.Position : new Vector3(foot.x, 0f, foot.y), splash.Splash);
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

        private void OnDisable()
        {
            m_Water?.Hide();
        }

        private void OnDestroy()
        {
            m_Subscription?.Dispose();
            m_WaterRings?.Clear();
            m_Water?.Dispose();
            m_Water = null;
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.2f, 0.6f, 1f, 0.6f);
            Gizmos.DrawWireCube(transform.position, new Vector3(2f, 0f, 2f));
        }
    }
}
