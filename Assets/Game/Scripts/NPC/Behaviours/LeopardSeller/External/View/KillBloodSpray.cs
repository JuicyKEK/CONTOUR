using Game.Scripts.NPC.Runtime.Data;
using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.LeopardSeller.View
{
    /// <summary>
    /// Частицы крови из ран (NpcKillBloodSpurt) по виду NpcKillBloodLook. Нити - тонкие, вытянутые по скорости; нить струи летит
    /// целой доли секунды и рвётся на мелкие капли. Мелкие капли и сгустки - почти круглые. Упав на пол (плоскость Floor), нить
    /// или капля исчезает и с заданной долей оставляет брызгу; у культи ещё несколько крупных брызг рядом. Частицы выпускает
    /// Tick по ранам (не модуль Emission): когда, сколько и с какой скоростью - по секундам анимации убийства.
    /// Объекты частиц - дети parent; живут, пока жив parent. Им же пользуется проба вида в редакторе (без Play).
    /// </summary>
    public sealed class KillBloodSpray
    {
        private const int MaxStrands = 700;
        private const int MaxSpecks = 2200;
        private const int MaxSplats = 220;
        private const int MaxSpeckSplats = 280;
        // Брызга лежит над полом на столько (м), чтобы не мерцать с ним.
        private const float SplatLift = 0.003f;
        // Нить куска и капли летят до пола; столько живут самое большее (с).
        private const float FallLifetime = 2f;

        private readonly ParticleSystem m_Strands;
        private readonly ParticleSystem m_Specks;
        private readonly ParticleSystem m_Splats;
        private readonly ParticleSystem m_SpeckSplats;
        private readonly Transform m_Floor;
        private readonly System.Random m_Random;
        private float[] m_Carry = new float[4];
        private float[] m_SpeckCarry = new float[4];
        private float[] m_FanRoll = new float[4];
        private bool[] m_BigDone = new bool[4];
        private Vector3[] m_LastPosition = new Vector3[4];
        private bool[] m_HasLast = new bool[4];

        public ParticleSystem Strands => m_Strands;
        public ParticleSystem Specks => m_Specks;
        public ParticleSystem Splats => m_Splats;
        public ParticleSystem SpeckSplats => m_SpeckSplats;
        public Transform Floor => m_Floor;

        public KillBloodSpray(Transform parent, Material drop, Material splat, int seed)
        {
            m_Random = new System.Random(seed);
            m_Strands = MakeSystem("KillBlood_Strands", parent);
            m_Specks = MakeSystem("KillBlood_Specks", m_Strands.transform);
            m_Splats = MakeSystem("KillBlood_Splats", m_Strands.transform);
            m_SpeckSplats = MakeSystem("KillBlood_SpeckSplats", m_Specks.transform);

            var floorObject = new GameObject("KillBlood_Floor");
            floorObject.transform.SetParent(parent, false);
            m_Floor = floorObject.transform;

            SetupFalling(m_Strands, drop, MaxStrands, (uint)seed);
            SetupFalling(m_Specks, drop, MaxSpecks, (uint)seed + 1u);
            SetupSplats(m_Splats, splat, MaxSplats, (uint)seed + 2u);
            SetupSplats(m_SpeckSplats, splat, MaxSpeckSplats, (uint)seed + 3u);

            // мелкие капли - и свои, и от порванной нити: от неё летят с её скоростью, чуть врозь
            var main = m_Specks.main;
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.35f);
            main.startColor = Color.white;
            var emission = m_Specks.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;
            var shape = m_Specks.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.002f;
            var inherit = m_Specks.inheritVelocity;
            inherit.enabled = true;
            inherit.mode = ParticleSystemInheritVelocityMode.Initial;
            inherit.curve = new ParticleSystem.MinMaxCurve(0.8f);
        }

        /// <summary>Вид нитей, капель и брызг - по look (можно менять на ходу).</summary>
        public void Apply(NpcKillBloodLook look)
        {
            var strandRenderer = m_Strands.GetComponent<ParticleSystemRenderer>();
            strandRenderer.velocityScale = look.Stretch;
            strandRenderer.lengthScale = look.MinLength;
            var speckRenderer = m_Specks.GetComponent<ParticleSystemRenderer>();
            speckRenderer.velocityScale = look.Stretch * 0.12f;
            speckRenderer.lengthScale = 1.25f;

            var speckMain = m_Specks.main;
            speckMain.startSize = new ParticleSystem.MinMaxCurve(look.SpeckSize.x, Mathf.Max(look.SpeckSize.x, look.SpeckSize.y));
            speckMain.startLifetime = new ParticleSystem.MinMaxCurve(look.SpeckLifetime.x, Mathf.Max(look.SpeckLifetime.x, look.SpeckLifetime.y));
            var speckEmission = m_Specks.emission;
            speckEmission.SetBursts(new[]
            {
                new ParticleSystem.Burst(0f, new ParticleSystem.MinMaxCurve(Mathf.Max(0, look.BreakDrops.x), Mathf.Max(look.BreakDrops.x, look.BreakDrops.y))),
            });

            var strandSub = m_Strands.subEmitters;
            Clear(strandSub);
            strandSub.enabled = true;

            if (look.SplatShare > 0f)
            {
                strandSub.AddSubEmitter(m_Splats, ParticleSystemSubEmitterType.Collision, ParticleSystemSubEmitterProperties.InheritNothing, look.SplatShare);
            }

            if (look.BreakDrops.y > 0)
            {
                strandSub.AddSubEmitter(m_Specks, ParticleSystemSubEmitterType.Death, ParticleSystemSubEmitterProperties.InheritColor, 1f);
            }

            var speckSub = m_Specks.subEmitters;
            Clear(speckSub);
            speckSub.enabled = look.SpeckSplatShare > 0f;

            if (look.SpeckSplatShare > 0f)
            {
                speckSub.AddSubEmitter(m_SpeckSplats, ParticleSystemSubEmitterType.Collision, ParticleSystemSubEmitterProperties.InheritNothing, look.SpeckSplatShare);
            }

            SetSplatLook(m_Splats, look.SplatSize, look.SplatSeconds);
            SetSplatLook(m_SpeckSplats, look.SpeckSplatSize, look.SplatSeconds);
        }

        /// <summary>Пол для брызг: плоскость через point, лицом вверх.</summary>
        public void PlaceFloor(Vector3 point)
        {
            m_Floor.SetPositionAndRotation(point + Vector3.up * SplatLift, Quaternion.identity);
        }

        /// <summary>Запустить частицы (в Play): капли выпускает Tick.</summary>
        public void Begin()
        {
            for (int i = 0; i < m_HasLast.Length; i++)
            {
                m_HasLast[i] = false;
                m_Carry[i] = 0f;
                m_SpeckCarry[i] = 0f;
                m_BigDone[i] = false;
                m_FanRoll[i] = Range(0f, 360f);
            }

            if (Application.isPlaying && !m_Strands.isPlaying)
            {
                m_Strands.Play(true);
            }
        }

        /// <summary>Убрать всю кровь.</summary>
        public void Clear()
        {
            m_Strands.Clear(true);
        }

        /// <summary>
        /// Рана index (своя дробь «частиц на потом», свой веер и своё прошлое место) в кадре: clipTime - секунда анимации убийства,
        /// position и direction - место раны и куда бьёт (мир). Выпускает столько частиц, сколько положено за deltaTime.
        /// </summary>
        public void Tick(int index, in NpcKillBloodSpurt wound, in NpcKillBloodLook look, Vector3 position, Vector3 direction,
            float clipTime, float deltaTime)
        {
            Ensure(index);
            var motion = Vector3.zero;

            if (m_HasLast[index] && deltaTime > 0f)
            {
                motion = (position - m_LastPosition[index]) / deltaTime;
            }

            m_LastPosition[index] = position;
            m_HasLast[index] = true;

            if (clipTime < wound.FromSeconds || clipTime > wound.ToSeconds || deltaTime <= 0f)
            {
                m_Carry[index] = 0f;
                return;
            }

            float since = clipTime - wound.FromSeconds;
            var axis = direction.sqrMagnitude > 1e-8f ? direction.normalized : Vector3.up;
            var phase = look.PhaseAt(wound.Kind, since, out float rate, out float speed);
            float power = wound.Power;
            var inherited = motion * look.InheritMotion;

            if (wound.Kind == NpcKillBloodWoundKind.Stump && !m_BigDone[index] && since >= look.BigSplatDelay)
            {
                m_BigDone[index] = true;
                EmitBigSplats(look, position, axis, power);
            }

            float count = rate * power * deltaTime + m_Carry[index];
            int emit = Mathf.FloorToInt(count);
            m_Carry[index] = count - emit;

            for (int i = 0; i < emit; i++)
            {
                switch (phase)
                {
                    case NpcKillBloodPhase.Spurt:
                    case NpcKillBloodPhase.Beat:
                    {
                        var dir = Fan(axis, m_FanRoll[index], look.FanAngle, look.FanThickness);
                        float strandSpeed = speed * power * Range(look.SpeedRange.x, Mathf.Max(look.SpeedRange.x, look.SpeedRange.y));
                        float width = Mathf.Lerp(look.StrandWidth.x, Mathf.Max(look.StrandWidth.x, look.StrandWidth.y), Sq(Range(0f, 1f)));
                        EmitStrand(position + Jitter(0.003f), dir * strandSpeed + inherited, width,
                            Range(look.StrandLifetime.x, Mathf.Max(look.StrandLifetime.x, look.StrandLifetime.y)), look);

                        float specks = look.SpeckShare + m_SpeckCarry[index];
                        int speckCount = Mathf.FloorToInt(specks);
                        m_SpeckCarry[index] = specks - speckCount;

                        for (int k = 0; k < speckCount; k++)
                        {
                            var speckDir = Fan(axis, m_FanRoll[index], look.FanAngle * look.SpeckSpread, look.FanThickness * look.SpeckSpread * 2f);
                            bool clot = Range(0f, 1f) < look.ClotChance;
                            float size = clot
                                ? Range(look.ClotSize.x, Mathf.Max(look.ClotSize.x, look.ClotSize.y))
                                : Mathf.Lerp(look.SpeckSize.x, Mathf.Max(look.SpeckSize.x, look.SpeckSize.y), Sq(Range(0f, 1f)));
                            float speckSpeed = speed * power * Range(0.2f, 0.85f) * (clot ? 0.6f : 1f);
                            EmitSpeck(position + Jitter(0.005f), speckDir * speckSpeed + inherited, size,
                                Range(look.SpeckLifetime.x, Mathf.Max(look.SpeckLifetime.x, look.SpeckLifetime.y)), look);
                        }

                        break;
                    }

                    case NpcKillBloodPhase.Thread:
                    {
                        float width = look.StrandWidth.x * Range(1f, 1.8f);
                        EmitStrand(position + Jitter(0.0015f), Vector3.down * speed * Range(0.8f, 1.2f) + inherited * 0.3f, width, FallLifetime, look);
                        break;
                    }

                    case NpcKillBloodPhase.Drip:
                    {
                        var dir = wound.Kind == NpcKillBloodWoundKind.Piece ? Vector3.down : Fan(axis, m_FanRoll[index], 15f, 15f);
                        float size = Mathf.Lerp(look.SpeckSize.x, Mathf.Max(look.SpeckSize.x, look.SpeckSize.y), Range(0.5f, 1f));
                        EmitSpeck(position + Jitter(0.003f), dir * speed * Range(0.5f, 1f) + inherited * 0.3f, size, FallLifetime, look);
                        break;
                    }
                }
            }
        }

        private void EmitStrand(Vector3 position, Vector3 velocity, float width, float lifetime, in NpcKillBloodLook look)
        {
            var p = new ParticleSystem.EmitParams
            {
                applyShapeToPosition = false,
                position = position,
                velocity = velocity,
                startSize = width,
                startLifetime = lifetime,
                startColor = Shade(look),
            };
            m_Strands.Emit(p, 1);
        }

        private void EmitSpeck(Vector3 position, Vector3 velocity, float size, float lifetime, in NpcKillBloodLook look)
        {
            var p = new ParticleSystem.EmitParams
            {
                applyShapeToPosition = false,
                position = position,
                velocity = velocity,
                startSize = size,
                startLifetime = lifetime,
                startColor = Shade(look),
            };
            m_Specks.Emit(p, 1);
        }

        // Крупные брызги у культи: на полу под раной и дальше по струе.
        private void EmitBigSplats(in NpcKillBloodLook look, Vector3 position, Vector3 axis, float power)
        {
            var flat = new Vector3(axis.x, 0f, axis.z);
            flat = flat.sqrMagnitude > 1e-4f ? flat.normalized : Quaternion.Euler(0f, Range(0f, 360f), 0f) * Vector3.forward;
            var side = new Vector3(-flat.z, 0f, flat.x);
            var basePoint = new Vector3(position.x, m_Floor.position.y, position.z);

            for (int i = 0; i < look.BigSplats; i++)
            {
                var p = new ParticleSystem.EmitParams
                {
                    applyShapeToPosition = false,
                    position = basePoint + flat * Range(0.02f, look.BigSplatReach * power) + side * Range(-0.06f, 0.06f),
                    velocity = Vector3.zero,
                    startSize = Range(look.BigSplatSize.x, Mathf.Max(look.BigSplatSize.x, look.BigSplatSize.y)),
                    startLifetime = Mathf.Max(0.1f, look.SplatSeconds),
                    rotation = Range(0f, 360f),
                    startColor = Color.white,
                };
                m_Splats.Emit(p, 1);
            }
        }

        // Направление в веере: плоскость веера повёрнута вокруг оси раны на roll; в плоскости - до fan градусов (чаще ближе к
        // оси), поперёк - до thickness.
        private Vector3 Fan(Vector3 axis, float roll, float fan, float thickness)
        {
            var side = Quaternion.AngleAxis(roll, axis) * Perpendicular(axis);
            var normal = Vector3.Cross(axis, side);
            float inPlane = (Range(0f, 1f) + Range(0f, 1f) - 1f) * fan;
            float across = Range(-thickness, thickness);
            return Quaternion.AngleAxis(inPlane, normal) * Quaternion.AngleAxis(across, side) * axis;
        }

        private Color Shade(in NpcKillBloodLook look)
        {
            float shade = Range(look.Shade.x, Mathf.Max(look.Shade.x, look.Shade.y));
            return new Color(look.Color.r * shade, look.Color.g * shade, look.Color.b * shade, 1f);
        }

        private Vector3 Jitter(float radius)
        {
            return new Vector3(Range(-1f, 1f), Range(-1f, 1f), Range(-1f, 1f)) * radius;
        }

        private static ParticleSystem MakeSystem(string name, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var system = go.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            return system;
        }

        private void SetupFalling(ParticleSystem system, Material material, int max, uint seed)
        {
            var main = system.main;
            main.playOnAwake = false;
            main.loop = true;
            main.duration = 1f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Local;
            main.gravityModifier = 1f;
            main.maxParticles = max;
            main.startSpeed = 0f;
            system.useAutoRandomSeed = false;
            system.randomSeed = seed;

            var emission = system.emission;
            emission.enabled = false;
            var shape = system.shape;
            shape.enabled = false;

            var collision = system.collision;
            collision.enabled = true;
            collision.type = ParticleSystemCollisionType.Planes;
            collision.SetPlane(0, m_Floor != null ? m_Floor : system.transform);
            collision.dampen = 1f;
            collision.bounce = 0f;
            collision.lifetimeLoss = 1f;
            collision.radiusScale = 0.5f;
            collision.sendCollisionMessages = false;

            var renderer = system.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.cameraVelocityScale = 0f;
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.minParticleSize = 0f;
            renderer.maxParticleSize = 1f;
        }

        private static void SetupSplats(ParticleSystem system, Material material, int max, uint seed)
        {
            var main = system.main;
            main.playOnAwake = false;
            main.loop = true;
            main.duration = 1f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Local;
            main.gravityModifier = 0f;
            main.startSpeed = 0f;
            main.maxParticles = max;
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = Color.white;
            system.useAutoRandomSeed = false;
            system.randomSeed = seed;

            var emission = system.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 1) });
            var shape = system.shape;
            shape.enabled = false;

            // брызга растекается за первые доли секунды
            var size = system.sizeOverLifetime;
            size.enabled = true;
            var curve = new AnimationCurve(new Keyframe(0f, 0.55f), new Keyframe(0.006f, 1f), new Keyframe(1f, 1f));
            size.size = new ParticleSystem.MinMaxCurve(1f, curve);

            var renderer = system.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.HorizontalBillboard;
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.maxParticleSize = 1f;
        }

        private static void SetSplatLook(ParticleSystem system, Vector2 size, float seconds)
        {
            var main = system.main;
            main.startLifetime = Mathf.Max(0.1f, seconds);
            main.startSize = new ParticleSystem.MinMaxCurve(size.x, Mathf.Max(size.x, size.y));
        }

        private static void Clear(ParticleSystem.SubEmittersModule sub)
        {
            while (sub.subEmittersCount > 0)
            {
                sub.RemoveSubEmitter(0);
            }
        }

        private void Ensure(int index)
        {
            if (index < m_Carry.Length)
            {
                return;
            }

            int size = Mathf.Max(index + 1, m_Carry.Length * 2);
            int old = m_Carry.Length;
            System.Array.Resize(ref m_Carry, size);
            System.Array.Resize(ref m_SpeckCarry, size);
            System.Array.Resize(ref m_FanRoll, size);
            System.Array.Resize(ref m_BigDone, size);
            System.Array.Resize(ref m_LastPosition, size);
            System.Array.Resize(ref m_HasLast, size);

            for (int i = old; i < size; i++)
            {
                m_FanRoll[i] = Range(0f, 360f);
            }
        }

        private float Range(float min, float max)
        {
            return min + (float)m_Random.NextDouble() * (max - min);
        }

        private static float Sq(float value)
        {
            return value * value;
        }

        private static Vector3 Perpendicular(Vector3 axis)
        {
            var other = Mathf.Abs(axis.y) < 0.9f ? Vector3.up : Vector3.right;
            return Vector3.Cross(axis, other).normalized;
        }
    }
}
