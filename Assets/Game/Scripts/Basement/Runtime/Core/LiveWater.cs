using System;
using Game.Scripts.Basement.Runtime.Data;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;

namespace Game.Scripts.Basement.Runtime.Core
{
    /// <summary>
    /// Живая вода вокруг игрока. Считает видеокарта (WaterFlow.compute) постоянным шагом 1/60 с, поэтому при 30 и 120
    /// кадрах в секунду вода одинаковая. Результат видят все плоскости с шейдером BasementWater, у которых включено
    /// Live Water. Успокоилась - расчёт останавливается. На паузе вода стоит вместе с игрой.
    /// </summary>
    public sealed class LiveWater : IDisposable
    {
        /// <summary>Сколько тел сразу толкают воду: 0 - игрок, остальные - монстры рядом с ним.</summary>
        public const int BodyCapacity = 4;

        // Столько же, сколько в WaterFlow.compute.
        private const int CoarseSize = LiveWaterObstacles.Size;
        private const int FineSize = 256;
        private const int LegCapacity = BodyCapacity * 2;
        private const int HitCapacity = 32;
        // Удар длится столько шагов расчёта (0,1 с): за один шаг в воде появлялась бы готовая дыра.
        private const int HitSteps = 6;
        private const int GroupSize = 8;

        private const float Step = 1f / 60f;
        // Кадр длиннее - вода отстаёт, а не догоняет рывком.
        private const int MaxStepsPerFrame = 4;
        // Течение считается двумя полушагами: вал перед бегущим быстрее 5 м/с, целый шаг на клетке 10 см его не выдержит.
        private const int FlowSteps = 2;
        private const float WalkSpeed = 2.5f;
        private const float RunSpeed = 5f;
        // Во сколько раз вал быстрее тела: так он виден впереди, а не остаётся под ногами.
        private const float FrontLead = 1.15f;
        private const float MaxDepth = 3.6f;
        private const float Gravity = 9.81f;
        private const float WindowSize = CoarseSize * LiveWaterObstacles.Cell;
        // Сколько секунд после последнего движения вода ещё считается.
        private const float QuietTime = 14f;

        private static readonly int s_FlowId = Shader.PropertyToID("_Flow");
        private static readonly int s_CarryId = Shader.PropertyToID("_Carry");
        private static readonly int s_RipplesId = Shader.PropertyToID("_Ripples");
        private static readonly int s_SolidId = Shader.PropertyToID("_Solid");
        private static readonly int s_FlowOutId = Shader.PropertyToID("_FlowOut");
        private static readonly int s_CarryOutId = Shader.PropertyToID("_CarryOut");
        private static readonly int s_RipplesOutId = Shader.PropertyToID("_RipplesOut");
        private static readonly int s_SurfaceOutId = Shader.PropertyToID("_SurfaceOut");
        private static readonly int s_OriginId = Shader.PropertyToID("_Origin");
        private static readonly int s_FlowSettingsId = Shader.PropertyToID("_FlowSettings");
        private static readonly int s_RippleSettingsId = Shader.PropertyToID("_RippleSettings");
        private static readonly int s_BodiesId = Shader.PropertyToID("_Bodies");
        private static readonly int s_BodyShapesId = Shader.PropertyToID("_BodyShapes");
        private static readonly int s_LegsId = Shader.PropertyToID("_Legs");
        private static readonly int s_LegShapesId = Shader.PropertyToID("_LegShapes");
        private static readonly int s_HitsId = Shader.PropertyToID("_Hits");
        private static readonly int s_HitCountId = Shader.PropertyToID("_HitCount");

        private static readonly int s_SurfaceMapId = Shader.PropertyToID("_LiveWaterSurface");
        private static readonly int s_CarryMapId = Shader.PropertyToID("_LiveWaterCarry");
        private static readonly int s_WindowId = Shader.PropertyToID("_LiveWaterWindow");

        // Вода на картинке одна: чья последняя, та и видна.
        private static LiveWater s_Shown;

        private readonly LiveWaterSettings m_Settings;
        private readonly ComputeShader m_Shader;
        private readonly LiveWaterObstacles m_Obstacles = new();
        private readonly CommandBuffer m_Commands = new() { name = "LiveWater" };
        private readonly RenderTexture[] m_Flow = new RenderTexture[2];
        private readonly RenderTexture[] m_Carry = new RenderTexture[2];
        private readonly RenderTexture[] m_Ripples = new RenderTexture[2];
        private readonly RenderTexture m_Surface;
        private readonly Vector2[] m_BodyFrom = new Vector2[BodyCapacity];
        private readonly Vector2[] m_BodyTo = new Vector2[BodyCapacity];
        private readonly Vector2[] m_BodyVelocities = new Vector2[BodyCapacity];
        private readonly float[] m_BodyForces = new float[BodyCapacity];
        private readonly Vector4[] m_StepBodies = new Vector4[BodyCapacity];
        private readonly Vector4[] m_StepBodyShapes = new Vector4[BodyCapacity];
        private readonly Vector4[] m_Legs = new Vector4[LegCapacity];
        private readonly Vector4[] m_StepLegs = new Vector4[LegCapacity];
        private readonly Vector4[] m_LegShapes = new Vector4[LegCapacity];
        private readonly Vector4[] m_StepLegShapes = new Vector4[LegCapacity];
        private readonly Vector4[] m_Hits = new Vector4[HitCapacity];
        private readonly int[] m_HitAges = new int[HitCapacity];
        private readonly Vector4[] m_StepHits = new Vector4[HitCapacity];
        private readonly int m_ClearKernel;
        private readonly int m_PushFlowKernel;
        private readonly int m_MoveLevelKernel;
        private readonly int m_DriftRipplesKernel;
        private readonly int m_SpreadRipplesKernel;
        private readonly int m_BuildSurfaceKernel;

        private Vector2Int m_Origin;
        private Vector2Int m_PreviousOrigin;
        private float m_PathTime;
        private float m_Depth;
        private int m_HitCount;
        private float m_Time;
        private float m_Quiet = QuietTime;
        private bool m_IsCleared;

        public LiveWater(LiveWaterSettings settings, ComputeShader shader)
        {
            m_Settings = settings;
            m_Shader = shader;
            m_ClearKernel = shader.FindKernel("Clear");
            m_PushFlowKernel = shader.FindKernel("PushFlow");
            m_MoveLevelKernel = shader.FindKernel("MoveLevel");
            m_DriftRipplesKernel = shader.FindKernel("DriftRipples");
            m_SpreadRipplesKernel = shader.FindKernel("SpreadRipples");
            m_BuildSurfaceKernel = shader.FindKernel("BuildSurface");

            for (int i = 0; i < 2; i++)
            {
                m_Flow[i] = CreateMap("Flow", CoarseSize, GraphicsFormat.R32G32B32A32_SFloat);
                m_Carry[i] = CreateMap("Carry", CoarseSize, GraphicsFormat.R16G16B16A16_SFloat);
                m_Ripples[i] = CreateMap("Ripples", FineSize, GraphicsFormat.R32G32_SFloat);
            }

            m_Surface = CreateMap("Surface", FineSize, GraphicsFormat.R16G16B16A16_SFloat);
        }

        public static bool IsSupported => SystemInfo.supportsComputeShaders;

        /// <summary>Вода ещё движется и считается.</summary>
        public bool IsMoving => m_Quiet < QuietTime;

        /// <summary>Попадает ли точка в окно вокруг center: волна оттуда дойдёт и будет видна.</summary>
        public static bool IsInWindow(Vector3 position, Vector3 center)
        {
            const float half = WindowSize * 0.5f - 1.2f;
            return Mathf.Abs(position.x - center.x) < half && Mathf.Abs(position.z - center.z) < half;
        }

        /// <summary>Тело прошло по воде. force - сила толчка: 1 - тело в воде по колено.</summary>
        public void PushBody(int body, Vector2 from, Vector2 to, float force)
        {
            if (m_BodyForces[body] <= 0f)
            {
                m_BodyFrom[body] = from;
            }

            m_BodyTo[body] = to;
            m_BodyForces[body] = force;
            Wake();
        }

        /// <summary>Нога прошла сквозь воду и подняла перед собой бугор.</summary>
        public void MoveLeg(int body, int side, Vector2 from, Vector2 to, float height, float radius)
        {
            int leg = body * 2 + side;
            bool isPushed = m_LegShapes[leg].x > 0f;
            m_Legs[leg] = isPushed ? new Vector4(m_Legs[leg].x, m_Legs[leg].y, to.x, to.y) : new Vector4(from.x, from.y, to.x, to.y);
            m_LegShapes[leg] = new Vector4(height, radius, 0f, 0f);
        }

        /// <summary>Удар по воде. strength 1 - обычный шаг, меньше нуля - всплеск вверх.</summary>
        public void Hit(Vector2 position, float strength, float radius)
        {
            if (m_HitCount < HitCapacity)
            {
                m_HitAges[m_HitCount] = 0;
                m_Hits[m_HitCount++] = new Vector4(position.x, position.y, strength * m_Settings.StepDepth, Mathf.Max(radius, 0.08f));
                Wake();
            }
        }

        /// <param name="center">Игрок: окно едет за ним.</param>
        /// <param name="level">Высота поверхности воды.</param>
        /// <param name="deltaTime">Время кадра. 0 - пауза.</param>
        public void Update(Vector3 center, float level, float deltaTime)
        {
            if (!IsMoving || deltaTime <= 0f)
            {
                return;
            }

            if (!m_Surface.IsCreated())
            {
                // Видеокарта потеряла текстуры: начать со спокойной воды.
                m_IsCleared = false;
            }

            m_Commands.Clear();
            MoveWindow(center);
            m_Obstacles.Update(m_Origin, level, m_Settings.Walls, m_Settings.ChecksPerFrame);

            m_Time = Mathf.Min(m_Time + deltaTime, Step * MaxStepsPerFrame);
            m_PathTime += deltaTime;
            m_Quiet += deltaTime;
            int steps = (int)(m_Time / Step);

            if (steps > 0)
            {
                m_Time -= steps * Step;
                UpdateDepth(UpdateBodyVelocities(), steps * Step);

                for (int i = 0; i < steps; i++)
                {
                    AddStep(i, steps);
                }

                BuildSurface();
                m_PathTime = 0f;
                Array.Clear(m_BodyForces, 0, m_BodyForces.Length);
                Array.Clear(m_LegShapes, 0, m_LegShapes.Length);
            }

            Graphics.ExecuteCommandBuffer(m_Commands);
            Show(center);
        }

        /// <summary>Убрать живую воду с картинки: её место займут прежние круги или спокойная вода.</summary>
        public void Hide()
        {
            m_Quiet = QuietTime;
            m_IsCleared = false;
            m_HitCount = 0;

            if (s_Shown == this)
            {
                s_Shown = null;
                Shader.SetGlobalVector(s_WindowId, Vector4.zero);
                Shader.SetGlobalTexture(s_SurfaceMapId, Texture2D.blackTexture);
                Shader.SetGlobalTexture(s_CarryMapId, Texture2D.blackTexture);
            }
        }

        /// <summary>Один пустой проход при загрузке: видеокарта готовит расчёт заранее, а не на первом шаге в воду.</summary>
        public void Prepare(Vector3 center)
        {
            m_Commands.Clear();
            MoveWindow(center);
            m_Depth = m_Settings.Depth;
            AddStep(0, 1);
            BuildSurface();
            Graphics.ExecuteCommandBuffer(m_Commands);
        }

        public void Dispose()
        {
            Hide();
            m_Obstacles.Dispose();
            m_Commands.Release();
            Release(m_Flow[0]);
            Release(m_Flow[1]);
            Release(m_Carry[0]);
            Release(m_Carry[1]);
            Release(m_Ripples[0]);
            Release(m_Ripples[1]);
            Release(m_Surface);
        }

        private void Wake()
        {
            m_Quiet = 0f;
        }

        private void MoveWindow(Vector3 center)
        {
            var origin = new Vector2Int(Mathf.RoundToInt(center.x / LiveWaterObstacles.Cell) - CoarseSize / 2,
                                        Mathf.RoundToInt(center.z / LiveWaterObstacles.Cell) - CoarseSize / 2);
            bool isFar = Mathf.Abs(origin.x - m_Origin.x) >= CoarseSize / 2 || Mathf.Abs(origin.y - m_Origin.y) >= CoarseSize / 2;
            m_Origin = origin;

            if (m_IsCleared && !isFar)
            {
                return;
            }

            m_PreviousOrigin = origin;
            m_IsCleared = true;
            m_Time = 0f;
            m_Obstacles.Forget();

            for (int i = 0; i < 2; i++)
            {
                m_Commands.SetComputeTextureParam(m_Shader, m_ClearKernel, s_FlowOutId, m_Flow[i]);
                m_Commands.SetComputeTextureParam(m_Shader, m_ClearKernel, s_CarryOutId, m_Carry[i]);
                m_Commands.SetComputeTextureParam(m_Shader, m_ClearKernel, s_RipplesOutId, m_Ripples[i]);
                m_Commands.SetComputeTextureParam(m_Shader, m_ClearKernel, s_SurfaceOutId, m_Surface);
                Dispatch(m_ClearKernel, FineSize);
            }
        }

        // Скорость самого быстрого тела.
        private float UpdateBodyVelocities()
        {
            float fastest = 0f;

            for (int i = 0; i < BodyCapacity; i++)
            {
                m_BodyVelocities[i] = m_BodyForces[i] > 0f
                    ? Vector2.ClampMagnitude((m_BodyTo[i] - m_BodyFrom[i]) / Mathf.Max(m_PathTime, 0.001f), 7f)
                    : Vector2.zero;
                fastest = Mathf.Max(fastest, m_BodyVelocities[i].magnitude);
            }

            return fastest;
        }

        // Вода для расчёта становится глубже сразу, как кто-то побежал, а мельчает плавно: вал успевает уйти вперёд.
        private void UpdateDepth(float speed, float deltaTime)
        {
            float lead = speed * FrontLead;
            float target = Mathf.Clamp(lead * lead / Gravity, m_Settings.Depth, MaxDepth);
            float rate = target > m_Depth ? 8f : 1.2f;
            m_Depth = Mathf.Clamp(Mathf.Lerp(m_Depth, target, 1f - Mathf.Exp(-rate * deltaTime)), m_Settings.Depth, MaxDepth);
        }

        private void SetSettings(float step)
        {
            m_Commands.SetComputeVectorParam(m_Shader, s_FlowSettingsId, new Vector4(step, m_Depth,
                Mathf.Exp(-step / m_Settings.FlowFade), Mathf.Exp(-step / m_Settings.LevelFade)));
            m_Commands.SetComputeVectorParam(m_Shader, s_RippleSettingsId, new Vector4(m_Settings.RippleDamping, m_Settings.Viscosity,
                Mathf.Exp(-step / m_Settings.MudFade), Mathf.Exp(-step / m_Settings.ChopFade)));
        }

        private void AddStep(int index, int count)
        {
            float from = (float)index / count;
            float to = (float)(index + 1) / count;
            m_Commands.SetComputeVectorParam(m_Shader, s_OriginId, new Vector4(m_Origin.x, m_Origin.y, m_PreviousOrigin.x, m_PreviousOrigin.y));
            m_PreviousOrigin = m_Origin;
            AddFlow(from, to);
            AddRipples(from, to);
        }

        private void AddFlow(float from, float to)
        {
            const float step = Step / FlowSteps;
            SetSettings(step);

            for (int i = 0; i < BodyCapacity; i++)
            {
                float speed = m_BodyVelocities[i].magnitude;
                float grip = speed > 0.05f ? 1f - Mathf.Exp(-m_Settings.BodyGrip * m_BodyForces[i] * step) : 0f;
                // Глубокую воду то же движение поднимает выше: высота вала не должна зависеть от того, какая глубина взята.
                float share = Mathf.Lerp(m_Settings.BodyShare, m_Settings.RunShare, Mathf.InverseLerp(WalkSpeed, RunSpeed, speed)) *
                              Mathf.Sqrt(m_Settings.Depth / m_Depth);
                m_StepBodyShapes[i] = new Vector4(m_Settings.BodyRadius, grip, share, Mathf.Min(speed / WalkSpeed, 2f) * m_BodyForces[i]);
            }

            m_Commands.SetComputeVectorArrayParam(m_Shader, s_BodyShapesId, m_StepBodyShapes);

            for (int i = 0; i < FlowSteps; i++)
            {
                float time = Mathf.Lerp(from, to, (i + 0.5f) / FlowSteps);

                for (int k = 0; k < BodyCapacity; k++)
                {
                    var body = Vector2.Lerp(m_BodyFrom[k], m_BodyTo[k], time);
                    m_StepBodies[k] = new Vector4(body.x, body.y, m_BodyVelocities[k].x, m_BodyVelocities[k].y);
                }

                m_Commands.SetComputeVectorArrayParam(m_Shader, s_BodiesId, m_StepBodies);

                SetInputs(m_PushFlowKernel);
                m_Commands.SetComputeTextureParam(m_Shader, m_PushFlowKernel, s_FlowOutId, m_Flow[1]);
                Dispatch(m_PushFlowKernel, CoarseSize);
                Swap(m_Flow);

                SetInputs(m_MoveLevelKernel);
                m_Commands.SetComputeTextureParam(m_Shader, m_MoveLevelKernel, s_FlowOutId, m_Flow[1]);
                m_Commands.SetComputeTextureParam(m_Shader, m_MoveLevelKernel, s_CarryOutId, m_Carry[1]);
                Dispatch(m_MoveLevelKernel, CoarseSize);
                Swap(m_Flow);
                Swap(m_Carry);
            }
        }

        // Доля удара на этот шаг: плавно вниз и плавно вверх, в сумме единица. Отработавшие удары убираются.
        private void AgeHits()
        {
            int alive = 0;

            for (int i = 0; i < m_HitCount; i++)
            {
                var hit = m_Hits[i];
                int age = m_HitAges[i];
                float share = (1f - Mathf.Cos(2f * Mathf.PI * (age + 0.5f) / HitSteps)) / HitSteps;
                m_StepHits[i] = new Vector4(hit.x, hit.y, hit.z * share, hit.w);

                if (age + 1 < HitSteps)
                {
                    m_Hits[alive] = hit;
                    m_HitAges[alive++] = age + 1;
                }
            }

            m_HitCount = alive;
        }

        private void AddRipples(float from, float to)
        {
            SetSettings(Step);

            for (int i = 0; i < LegCapacity; i++)
            {
                var leg = m_Legs[i];
                var start = Vector2.Lerp(new Vector2(leg.x, leg.y), new Vector2(leg.z, leg.w), from);
                var end = Vector2.Lerp(new Vector2(leg.x, leg.y), new Vector2(leg.z, leg.w), to);
                m_StepLegs[i] = new Vector4(start.x, start.y, end.x, end.y);
                m_StepLegShapes[i] = m_LegShapes[i].y > 0f ? m_LegShapes[i] : new Vector4(0f, 1f, 0f, 0f);
            }

            m_Commands.SetComputeVectorArrayParam(m_Shader, s_LegsId, m_StepLegs);
            m_Commands.SetComputeVectorArrayParam(m_Shader, s_LegShapesId, m_StepLegShapes);
            m_Commands.SetComputeFloatParam(m_Shader, s_HitCountId, m_HitCount);
            AgeHits();
            m_Commands.SetComputeVectorArrayParam(m_Shader, s_HitsId, m_StepHits);

            SetInputs(m_DriftRipplesKernel);
            m_Commands.SetComputeTextureParam(m_Shader, m_DriftRipplesKernel, s_RipplesOutId, m_Ripples[1]);
            Dispatch(m_DriftRipplesKernel, FineSize);
            Swap(m_Ripples);

            SetInputs(m_SpreadRipplesKernel);
            m_Commands.SetComputeTextureParam(m_Shader, m_SpreadRipplesKernel, s_RipplesOutId, m_Ripples[1]);
            Dispatch(m_SpreadRipplesKernel, FineSize);
            Swap(m_Ripples);
        }

        private void BuildSurface()
        {
            SetInputs(m_BuildSurfaceKernel);
            m_Commands.SetComputeTextureParam(m_Shader, m_BuildSurfaceKernel, s_SurfaceOutId, m_Surface);
            Dispatch(m_BuildSurfaceKernel, FineSize);
        }

        private void SetInputs(int kernel)
        {
            m_Commands.SetComputeTextureParam(m_Shader, kernel, s_FlowId, m_Flow[0]);
            m_Commands.SetComputeTextureParam(m_Shader, kernel, s_CarryId, m_Carry[0]);
            m_Commands.SetComputeTextureParam(m_Shader, kernel, s_RipplesId, m_Ripples[0]);
            m_Commands.SetComputeTextureParam(m_Shader, kernel, s_SolidId, m_Obstacles.Map);
        }

        private void Dispatch(int kernel, int size)
        {
            m_Commands.DispatchCompute(m_Shader, kernel, size / GroupSize, size / GroupSize, 1);
        }

        // x, y - середина окна, z - сколько раз окно укладывается в метр, w - половина видимой части.
        private void Show(Vector3 center)
        {
            s_Shown = this;
            Shader.SetGlobalTexture(s_SurfaceMapId, m_Surface);
            Shader.SetGlobalTexture(s_CarryMapId, m_Carry[0]);
            Shader.SetGlobalVector(s_WindowId, new Vector4(center.x, center.z, 1f / WindowSize, WindowSize * 0.5f - 0.2f));
        }

        private static void Swap(RenderTexture[] pair)
        {
            (pair[0], pair[1]) = (pair[1], pair[0]);
        }

        private static RenderTexture CreateMap(string name, int size, GraphicsFormat format)
        {
            var map = new RenderTexture(size, size, 0, format)
            {
                name = $"LiveWater_{name}",
                enableRandomWrite = true,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Repeat,
                hideFlags = HideFlags.HideAndDontSave
            };
            map.Create();
            return map;
        }

        private static void Release(RenderTexture map)
        {
            map.Release();

            if (Application.isPlaying)
            {
                UnityEngine.Object.Destroy(map);
            }
            else
            {
                UnityEngine.Object.DestroyImmediate(map);
            }
        }
    }
}
