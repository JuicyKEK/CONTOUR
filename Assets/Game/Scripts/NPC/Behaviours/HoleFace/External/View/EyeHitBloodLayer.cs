using System.Collections;
using Game.Scripts.NPC.Runtime.Data;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Scripts.NPC.Behaviours.HoleFace.View
{
    /// <summary>
    /// Кровь в глазу при ударе (вид BloodA / BloodB в NpcKillScreenEffect.Look) на холсте EyeStabScreenView: на каждый глаз
    /// две картинки с шейдером Game/UI/EyeHitBlood - снизу свечение (вспышка и муть, прибавляются), сверху плёнка крови
    /// (умножает картинку и к концу чернеет). Картинки - только по рамке зоны глаза. Когда кровь глаза совсем почернела
    /// (BlackFromTo.y), её картинки выключаются, а вместо них включается обычное чёрное этого глаза той же формы
    /// (EyeStabScreenView), так что дорогой шейдер работает только пока виден.
    /// Текстуры строятся один раз, пока данные не поменялись; в кадре - только время в материалах, без аллокаций.
    /// Пиксели текстур можно посчитать заранее в фоновом потоке (Draft).
    /// Правый глаз «во весь экран» (NpcKillScreenEffect.RightHitCovers): его картинки - на весь экран и первыми на холсте
    /// (ниже чёрного левого глаза), зона - белая; в конце его чёрное - весь экран (EyeStabScreenView).
    /// </summary>
    public sealed class EyeHitBloodLayer
    {
        private const int ZoneWidth = 512;
        private const int FullZoneHeight = ZoneWidth * 9 / 16;
        private const int VesselsWidth = 1024;
        private const int RightSeedOffset = 12;

        private static readonly int ZoneId = Shader.PropertyToID("_Zone");
        private static readonly int VesselsId = Shader.PropertyToID("_Vessels");
        private static readonly int NoiseId = Shader.PropertyToID("_Noise");
        private static readonly int GlowId = Shader.PropertyToID("_Glow");
        private static readonly int SrcBlendId = Shader.PropertyToID("_SrcBlend");
        private static readonly int DstBlendId = Shader.PropertyToID("_DstBlend");
        private static readonly int TimeId = Shader.PropertyToID("_T");
        private static readonly int HitId = Shader.PropertyToID("_Hit");
        private static readonly int AspectId = Shader.PropertyToID("_Aspect");
        private static readonly int MirrorId = Shader.PropertyToID("_Mirror");
        private static readonly int UVRectId = Shader.PropertyToID("_UVRect");
        private static readonly int SeedId = Shader.PropertyToID("_Seed");
        private static readonly int FlashId = Shader.PropertyToID("_Flash");
        private static readonly int FlashColorId = Shader.PropertyToID("_FlashColor");
        private static readonly int FloodId = Shader.PropertyToID("_Flood");
        private static readonly int ThickId = Shader.PropertyToID("_Thick");
        private static readonly int Thick2Id = Shader.PropertyToID("_Thick2");
        private static readonly int AbsorbId = Shader.PropertyToID("_Absorb");
        private static readonly int AbsorbDarkId = Shader.PropertyToID("_AbsorbDark");
        private static readonly int VeinId = Shader.PropertyToID("_Vein");
        private static readonly int MurkId = Shader.PropertyToID("_Murk");
        private static readonly int MurkColorId = Shader.PropertyToID("_MurkColor");
        private static readonly int BlackId = Shader.PropertyToID("_Black");
        private static readonly int DripCountId = Shader.PropertyToID("_DripCount");
        private static readonly int DripsId = Shader.PropertyToID("_Drips");
        private static readonly int DripTimeId = Shader.PropertyToID("_DripTime");
        private static readonly int RaysId = Shader.PropertyToID("_Rays");
        private static readonly int VeinGlowId = Shader.PropertyToID("_VeinGlow");
        private static readonly int VeinColorId = Shader.PropertyToID("_VeinColor");

        private readonly RectTransform m_Root;
        private readonly Eye m_Left = new Eye();
        private readonly Eye m_Right = new Eye();
        private Texture2D m_Noise;
        private Shader m_Shader;
        private float m_Clock;
        private float m_BlackTo;
        private bool m_IsPlaying;

        // Зоны: правая - своя или та же левая, отражённая.
        private Texture2D m_LeftZone;
        private Texture2D m_RightZone;
        private Texture2D m_LeftZoneShape;
        private Texture2D m_RightZoneShape;
        private float m_ZoneSoftness = -1f;
        private bool m_IsRightMirrored;
        private bool m_IsRightFull;
        private Texture2D m_FullZone;

        /// <summary>Идёт кровь хотя бы у одного глаза.</summary>
        public bool IsPlaying => m_IsPlaying;

        public EyeHitBloodLayer(RectTransform root)
        {
            m_Root = root;
        }

        /// <summary>
        /// Слой, текстуры и настройки по данным. leftHit / rightHit - места ударов в долях экрана (уже под его ширину),
        /// leftBlack / rightBlack - чёрное глаз той же формы, что включается, когда кровь совсем почернела.
        /// draft - досчитанная заготовка для этих же данных; null - недостающие текстуры считаются здесь же.
        /// </summary>
        public void Prepare(Shader shader, NpcKillScreenEffect effect, NpcEyeHitBlood blood, Vector2 leftHit, Vector2 rightHit,
            RawImage leftBlack, RawImage rightBlack, float aspect, Draft draft)
        {
            if (shader == null)
            {
                return;
            }

            if (m_Shader != shader)
            {
                DestroyMaterials();
                m_Shader = shader;
            }

            UpdateNoise(draft);
            UpdateZones(effect, draft);
            UpdateLeftVessels(blood, leftHit, draft);
            UpdateRightVessels(blood, rightHit, draft);
            m_Left.Ensure(m_Root, "LeftBlood", shader);
            m_Right.Ensure(m_Root, "RightBlood", shader);
            m_Left.SetOrder(false);
            m_Right.SetOrder(m_IsRightFull);
            m_Left.Black = leftBlack;
            m_Right.Black = rightBlack;
            m_BlackTo = effect.BlackFromTo.y;

            // Соотношение сторон холста слоя (его даёт EyeStabScreenView), не Screen.
            if (aspect <= 0f)
            {
                aspect = (float)Screen.width / Mathf.Max(1, Screen.height);
            }

            m_Left.Setup(m_LeftZone, m_LeftZoneBounds, false, m_Noise, effect, blood, blood.Seed, leftHit, aspect, false);
            m_Right.Setup(m_RightZone, m_RightZoneBounds, m_IsRightMirrored || m_IsRightFull, m_Noise, effect, blood,
                blood.Seed + RightSeedOffset, rightHit, aspect, m_IsRightFull);
        }

        /// <summary>
        /// Создать текстуры заранее из досчитанной заготовки, за шаг - одну (зоны - вместе), чтобы не все в одном кадре.
        /// Остановиться можно на любом шаге: чего нет, создаст Prepare.
        /// </summary>
        public IEnumerator CreateTextures(NpcKillScreenEffect effect, Vector2 leftHit, Vector2 rightHit, Draft draft)
        {
            UpdateNoise(draft);
            yield return null;
            UpdateZones(effect, draft);
            yield return null;
            UpdateLeftVessels(effect.Blood, leftHit, draft);
            yield return null;
            UpdateRightVessels(effect.Blood, rightHit, draft);
            yield return null;
        }

        /// <summary>Пустить кровь с секунды clipTime анимации убийства; удары - в LeftHitTime / RightHitTime из данных.</summary>
        public void Play(NpcKillScreenEffect effect, float clipTime)
        {
            m_Clock = clipTime;
            m_Left.HitTime = effect.LeftHitTime;
            m_Right.HitTime = effect.RightHitTime;
            m_Left.IsDone = effect.LeftHitTime < 0f || !m_Left.IsReady;
            m_Right.IsDone = effect.RightHitTime < 0f || !m_Right.IsReady;
            m_IsPlaying = !m_Left.IsDone || !m_Right.IsDone;
            Tick(0f);
        }

        /// <summary>Каждый кадр, пока идёт: время в материалах; почерневший глаз - на обычное чёрное.</summary>
        public void Tick(float deltaTime)
        {
            if (!m_IsPlaying)
            {
                return;
            }

            m_Clock += deltaTime;
            m_Left.Tick(m_Clock, m_BlackTo);
            m_Right.Tick(m_Clock, m_BlackTo);
            m_IsPlaying = !m_Left.IsDone || !m_Right.IsDone;
        }

        /// <summary>Убрать кровь (чёрное глаз убирает EyeStabScreenView).</summary>
        public void Hide()
        {
            m_IsPlaying = false;
            m_Left.SetVisible(false);
            m_Right.SetVisible(false);
        }

        /// <summary>Удалить созданное: картинки уходят вместе с холстом, здесь - материалы и текстуры.</summary>
        public void Dispose()
        {
            DestroyMaterials();
            m_Left.DestroyTextures();
            m_Right.DestroyTextures();
            DestroyZones();
            Destroy(ref m_FullZone);
            Destroy(ref m_Noise);
        }

        private static Texture2D BuildWhite()
        {
            var texture = new Texture2D(4, 4, TextureFormat.RGBA32, false, true)
            {
                name = "full screen (eye hit zone)",
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave,
            };
            var pixels = new Color32[16];

            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = new Color32(255, 255, 255, 255);
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        private Rect m_LeftZoneBounds;
        private Rect m_RightZoneBounds;

        private void UpdateNoise(Draft draft)
        {
            if (m_Noise == null)
            {
                m_Noise = draft != null ? EyeHitTextures.CreateNoise(draft.Noise) : EyeHitTextures.BuildNoise();
            }
        }

        private void UpdateLeftVessels(NpcEyeHitBlood blood, Vector2 hit, Draft draft)
        {
            m_Left.UpdateVessels(m_LeftZone, m_LeftZoneBounds, false, blood, blood.Seed, hit, false, draft?.LeftVessels);
        }

        private void UpdateRightVessels(NpcEyeHitBlood blood, Vector2 hit, Draft draft)
        {
            m_Right.UpdateVessels(m_RightZone, m_RightZoneBounds, m_IsRightMirrored || m_IsRightFull, blood,
                blood.Seed + RightSeedOffset, hit, m_IsRightFull, draft?.RightVessels);
        }

        private void UpdateZones(NpcKillScreenEffect effect, Draft draft)
        {
            bool mirrored = effect.RightBlackMask == null;
            bool full = effect.RightCoversRest;

            if (m_LeftZone != null && m_LeftZoneShape == effect.BlackMask && m_RightZoneShape == effect.RightBlackMask &&
                Mathf.Approximately(m_ZoneSoftness, effect.BlackSoftness) && m_IsRightFull == full)
            {
                return;
            }

            DestroyZones();
            m_LeftZoneShape = effect.BlackMask;
            m_RightZoneShape = effect.RightBlackMask;
            m_ZoneSoftness = effect.BlackSoftness;
            m_IsRightMirrored = mirrored;
            m_IsRightFull = full;

            var left = draft != null ? draft.LeftZone : ComputeZone(effect.BlackMask, effect.BlackSoftness);
            m_LeftZone = EyeHitTextures.CreateZone(left, effect.BlackMask);
            m_LeftZoneBounds = left.Bounds;
            m_Left.ZoneAlpha = left.Alpha;
            m_Left.ZoneHeight = left.Height;

            if (full)
            {
                // во весь экран: зона белая (R, G, B = 1), сосуды растут от края экрана и от места удара
                m_FullZone ??= BuildWhite();
                m_RightZone = m_FullZone;
                m_RightZoneBounds = new Rect(0f, 0f, 1f, 1f);
                m_Right.ZoneHeight = FullZoneHeight;
                m_Right.ZoneAlpha = draft != null ? draft.RightZone.Alpha : EyeHitTextures.FullZoneAlpha(ZoneWidth, FullZoneHeight);
                m_Right.ZoneWidthOverride = ZoneWidth;
            }
            else if (mirrored)
            {
                m_RightZone = m_LeftZone;
                m_RightZoneBounds = m_LeftZoneBounds;
                m_Right.ZoneAlpha = left.Alpha;
                m_Right.ZoneHeight = left.Height;
            }
            else
            {
                var right = draft != null ? draft.RightZone : ComputeZone(effect.RightBlackMask, effect.BlackSoftness);
                m_RightZone = EyeHitTextures.CreateZone(right, effect.RightBlackMask);
                m_RightZoneBounds = right.Bounds;
                m_Right.ZoneAlpha = right.Alpha;
                m_Right.ZoneHeight = right.Height;
            }

            // новые зоны - новые сосуды
            m_Left.DestroyTextures();
            m_Right.DestroyTextures();
        }

        private static EyeHitTextures.Zone ComputeZone(Texture2D shape, float softness)
        {
            return EyeHitTextures.ComputeZone(EyeHitTextures.ReadShape(shape), softness, ZoneWidth);
        }

        private void DestroyZones()
        {
            if (m_RightZone != m_LeftZone && m_RightZone != m_FullZone)
            {
                Destroy(ref m_RightZone);
            }

            m_RightZone = null;
            Destroy(ref m_LeftZone);
        }

        private void DestroyMaterials()
        {
            m_Left.DestroyMaterials();
            m_Right.DestroyMaterials();
        }

        private static void Destroy<T>(ref T target) where T : Object
        {
            if (target != null)
            {
                Object.Destroy(target);
            }

            target = null;
        }

        // Сколько тянутся сосуды внутрь зоны (в данных не задано - 0,15 высоты).
        private static float VesselReach(NpcEyeHitBlood blood) => blood.VeinReach > 0f ? blood.VeinReach : 0.15f;

        // Место удара в долях зоны (у отражённой - зеркально).
        private static Vector2 VesselHit(Vector2 hit, bool isMirrored) => new Vector2(isMirrored ? 1f - hit.x : hit.x, hit.y);

        /// <summary>
        /// Заготовка: пиксели чёрного и текстур крови, посчитанные заранее для этих данных. Создаётся на главном потоке (читает
        /// формы), Compute - в фоновом: объектов Unity не трогает. Готовое берут снова на главном, когда Compute закончил
        /// (IsReady) и данные те же (IsFor).
        /// </summary>
        public sealed class Draft
        {
            private readonly NpcKillScreenEffect m_Effect;
            private readonly NpcEyeHitBlood m_Blood;
            private readonly EyeHitTextures.Shape m_LeftShape;
            private readonly EyeHitTextures.Shape m_RightShape;
            private readonly bool m_UsesBlood;
            private readonly bool m_IsRightFull;
            private readonly bool m_IsRightMirrored;
            private readonly Vector2 m_LeftHit;
            private readonly Vector2 m_RightHit;
            private readonly Vector2 m_LeftVesselHit;
            private readonly Vector2 m_RightVesselHit;
            private readonly float m_VesselReach;
            private volatile bool m_IsDropped;

            /// <summary>Досчитана; ставит на главном потоке тот, кто дождался Compute.</summary>
            public bool IsReady { get; set; }

            // чёрное (EyeStabBlackMask); null - формы нет или она не читается
            public byte[] LeftMask { get; private set; }
            public byte[] RightMask { get; private set; }

            // кровь; у правого глаза «во весь экран» от зоны нужен только R-канал
            public Color32[] Noise { get; private set; }
            public EyeHitTextures.Zone LeftZone { get; private set; }
            public EyeHitTextures.Zone RightZone { get; private set; }
            public byte[] LeftVessels { get; private set; }
            public byte[] RightVessels { get; private set; }

            public Draft(NpcKillScreenEffect effect, Vector2 leftHit, Vector2 rightHit)
            {
                m_Effect = effect;
                m_Blood = effect.Blood;
                m_LeftShape = EyeHitTextures.ReadShape(effect.BlackMask);
                m_RightShape = EyeHitTextures.ReadShape(effect.RightBlackMask);
                m_UsesBlood = effect.UsesBlood;
                m_IsRightFull = effect.RightCoversRest;
                m_IsRightMirrored = effect.RightBlackMask == null;
                m_LeftHit = leftHit;
                m_RightHit = rightHit;
                m_LeftVesselHit = VesselHit(leftHit, false);
                m_RightVesselHit = VesselHit(rightHit, m_IsRightMirrored || m_IsRightFull);
                m_VesselReach = VesselReach(m_Blood);
            }

            /// <summary>Посчитана для этих данных (сравнение точное: результат тот же, что у расчёта на месте).</summary>
            public bool IsFor(NpcKillScreenEffect effect, Vector2 leftHit, Vector2 rightHit)
            {
                var blood = effect.Blood;
                return effect.BlackMask == m_Effect.BlackMask && effect.RightBlackMask == m_Effect.RightBlackMask &&
                       effect.BlackSoftness.Equals(m_Effect.BlackSoftness) && effect.UsesBlood == m_UsesBlood &&
                       effect.RightCoversRest == m_IsRightFull && blood.Seed == m_Blood.Seed &&
                       blood.VesselCount == m_Blood.VesselCount && blood.VeinReach.Equals(m_Blood.VeinReach) &&
                       leftHit.Equals(m_LeftHit) && rightHit.Equals(m_RightHit);
            }

            /// <summary>Больше не нужна: расчёт остановится после текущей текстуры.</summary>
            public void Drop() => m_IsDropped = true;

            /// <summary>Весь расчёт (фоновый поток).</summary>
            public void Compute()
            {
                LeftMask = ComputeMask(m_LeftShape);
                RightMask = ComputeMask(m_RightShape);

                if (!m_UsesBlood || m_IsDropped)
                {
                    return;
                }

                Noise = EyeHitTextures.ComputeNoise();

                if (m_IsDropped)
                {
                    return;
                }

                // у правого - весь экран, та же левая зона или своя (как в UpdateZones)
                LeftZone = EyeHitTextures.ComputeZone(m_LeftShape, m_Effect.BlackSoftness, ZoneWidth);
                RightZone = m_IsRightFull
                    ? new EyeHitTextures.Zone { Alpha = EyeHitTextures.FullZoneAlpha(ZoneWidth, FullZoneHeight), Height = FullZoneHeight }
                    : m_IsRightMirrored ? LeftZone : EyeHitTextures.ComputeZone(m_RightShape, m_Effect.BlackSoftness, ZoneWidth);

                if (m_IsDropped)
                {
                    return;
                }

                LeftVessels = ComputeVessels(LeftZone, m_Blood.Seed, m_LeftVesselHit);

                if (m_IsDropped)
                {
                    return;
                }

                RightVessels = ComputeVessels(RightZone, m_Blood.Seed + RightSeedOffset, m_RightVesselHit);
            }

            private byte[] ComputeMask(EyeHitTextures.Shape shape)
            {
                return shape.Pixels != null
                    ? EyeStabBlackMask.Compute(shape.Pixels, shape.Width, shape.Height, m_Effect.BlackSoftness)
                    : null;
            }

            private byte[] ComputeVessels(EyeHitTextures.Zone zone, int seed, Vector2 vesselHit)
            {
                return EyeHitTextures.ComputeVessels(zone.Alpha, ZoneWidth, zone.Height, VesselsWidth, m_Blood.VesselCount, seed,
                    m_VesselReach, vesselHit);
            }
        }

        // Один глаз: свечение и плёнка, их материалы, сосуды, время удара.
        private sealed class Eye
        {
            public RawImage Black;
            public float HitTime;
            public bool IsDone;
            public float[] ZoneAlpha;
            public int ZoneHeight;
            public int ZoneWidthOverride;

            private RawImage m_Glow;
            private RawImage m_Film;
            private Material m_GlowMaterial;
            private Material m_FilmMaterial;
            private Texture2D m_Vessels;
            private int m_VesselsSeed;
            private int m_VesselsCount = -1;
            private float m_VesselsReach = -1f;
            private Vector2 m_VesselsHit;
            private bool m_IsVisible;
            private bool m_HasZone;
            private readonly Vector4[] m_Drips = new Vector4[6];
            private readonly Vector4[] m_DripTimes = new Vector4[6];
            private readonly Vector4[] m_Rays = new Vector4[3];

            public bool IsReady => m_HasZone && m_GlowMaterial != null && m_FilmMaterial != null;

            public void Ensure(RectTransform root, string objectName, Shader shader)
            {
                if (m_Glow == null)
                {
                    m_Glow = CreateImage(root, objectName + "Glow");
                    m_Film = CreateImage(root, objectName + "Film");
                }

                if (m_GlowMaterial == null)
                {
                    m_GlowMaterial = new Material(shader) { name = objectName + " Glow", hideFlags = HideFlags.DontSave };
                    m_GlowMaterial.SetFloat(GlowId, 1f);
                    m_GlowMaterial.SetFloat(SrcBlendId, (float)UnityEngine.Rendering.BlendMode.One);
                    m_GlowMaterial.SetFloat(DstBlendId, (float)UnityEngine.Rendering.BlendMode.One);
                    m_Glow.material = m_GlowMaterial;
                }

                if (m_FilmMaterial == null)
                {
                    m_FilmMaterial = new Material(shader) { name = objectName + " Film", hideFlags = HideFlags.DontSave };
                    m_FilmMaterial.SetFloat(GlowId, 0f);
                    m_FilmMaterial.SetFloat(SrcBlendId, (float)UnityEngine.Rendering.BlendMode.DstColor);
                    m_FilmMaterial.SetFloat(DstBlendId, (float)UnityEngine.Rendering.BlendMode.Zero);
                    m_Film.material = m_FilmMaterial;
                }
            }

            /// <summary>Правый «во весь экран» - первыми на холсте (ниже чёрного левого), иначе - последними.</summary>
            public void SetOrder(bool isBelow)
            {
                if (m_Glow == null)
                {
                    return;
                }

                if (isBelow)
                {
                    m_Film.transform.SetAsFirstSibling();
                    m_Glow.transform.SetAsFirstSibling();
                }
                else
                {
                    m_Glow.transform.SetAsLastSibling();
                    m_Film.transform.SetAsLastSibling();
                }
            }

            /// <summary>
            /// Сосуды в долях зоны, место удара - откуда растёт четверть деревьев. Те же данные - остаются прежние. ready - их
            /// пиксели из заготовки (null - посчитать здесь).
            /// </summary>
            public void UpdateVessels(Texture2D zone, Rect zoneBounds, bool isMirrored, NpcEyeHitBlood blood, int seed, Vector2 hit,
                bool isFull, byte[] ready)
            {
                m_HasZone = zone != null && zoneBounds.width > 0f && zoneBounds.height > 0f;

                if (!m_HasZone)
                {
                    return;
                }

                float reach = VesselReach(blood);
                var vesselHit = VesselHit(hit, isMirrored);
                int zoneWidth = isFull && ZoneWidthOverride > 0 ? ZoneWidthOverride : zone.width;

                if (m_Vessels == null || m_VesselsSeed != seed || m_VesselsCount != blood.VesselCount ||
                    !Mathf.Approximately(m_VesselsReach, reach) || (m_VesselsHit - vesselHit).sqrMagnitude > 1e-6f)
                {
                    DestroyTextures();
                    m_VesselsSeed = seed;
                    m_VesselsCount = blood.VesselCount;
                    m_VesselsReach = reach;
                    m_VesselsHit = vesselHit;
                    m_Vessels = ready != null
                        ? EyeHitTextures.CreateVessels(ready, VesselsWidth, seed)
                        : EyeHitTextures.BuildVessels(ZoneAlpha, zoneWidth, ZoneHeight, VesselsWidth, blood.VesselCount, seed,
                            reach, vesselHit);
                }
            }

            /// <summary>Рамка на экране и настройки материалов; зона и сосуды уже есть (UpdateVessels).</summary>
            public void Setup(Texture2D zone, Rect zoneBounds, bool isMirrored, Texture2D noise, NpcKillScreenEffect effect,
                NpcEyeHitBlood blood, int seed, Vector2 hit, float aspect, bool isFull)
            {
                if (!m_HasZone)
                {
                    return;
                }

                // рамка зоны на экране (у отражённой - зеркально)
                var rect = isMirrored
                    ? Rect.MinMaxRect(1f - zoneBounds.xMax, zoneBounds.yMin, 1f - zoneBounds.xMin, zoneBounds.yMax)
                    : zoneBounds;
                Place(m_Glow, rect);
                Place(m_Film, rect);

                // подтёки и лучи вспышки - один и тот же узор при каждом убийстве
                var random = new System.Random(seed + 77);

                for (int i = 0; i < m_Drips.Length; i++)
                {
                    m_Drips[i] = new Vector4(hit.x + (Next(random) - 0.5f) * 0.45f / aspect * 1.6f, Range(random, 0.82f, 0.97f),
                        Range(random, 0.22f, 0.42f), Range(random, 0.0022f, 0.004f));
                    m_DripTimes[i] = new Vector4(Range(random, 0.1f, 0.35f), 0f, 0f, 0f);
                }

                random = new System.Random(seed + 5);

                for (int i = 0; i < m_Rays.Length; i++)
                {
                    m_Rays[i] = new Vector4(Range(random, -Mathf.PI, Mathf.PI), Range(random, 0.14f, 0.28f),
                        Range(random, 0.25f, 0.6f), Range(random, 0.5f, 1f));
                }

                var noiseOffset = new Vector4(Frac(seed * 0.1373f) * 7f, Frac(seed * 0.2917f) * 7f, 0f, 0f);

                // во весь экран фронт заливки доходит до дальнего от удара угла экрана (в высотах экрана)
                float floodReach = 0f;

                if (isFull)
                {
                    float far = 0f;

                    foreach (var corner in new[] { Vector2.zero, Vector2.right, Vector2.up, Vector2.one })
                    {
                        far = Mathf.Max(far, new Vector2((corner.x - hit.x) * aspect, corner.y - hit.y).magnitude);
                    }

                    floodReach = Mathf.Max(1.35f, 1.6f * far + 0.6f);   // и при самом неровном фронте (шум) угол залит
                }

                var veinColor = blood.MurkColor * 2.2f;
                veinColor.a = 1f;
                var absorb = Absorb(blood.BloodColor);
                absorb.w = blood.Density;

                foreach (var material in new[] { m_GlowMaterial, m_FilmMaterial })
                {
                    material.SetTexture(ZoneId, zone);
                    material.SetTexture(VesselsId, m_Vessels);
                    material.SetTexture(NoiseId, noise);
                    material.SetFloat(TimeId, -1f);
                    material.SetVector(HitId, hit);
                    material.SetFloat(AspectId, aspect);
                    material.SetFloat(MirrorId, isMirrored ? 1f : 0f);
                    material.SetVector(UVRectId, new Vector4(rect.x, rect.y, rect.width, rect.height));
                    material.SetVector(SeedId, noiseOffset);
                    material.SetVector(FlashId, new Vector4(blood.Flash, blood.FlashSeconds * 0.28f, blood.FlashSeconds, blood.FlashRays));
                    material.SetColor(FlashColorId, blood.FlashColor);
                    material.SetVector(FloodId, new Vector4(0.03f, blood.FloodSeconds, blood.FromLid, floodReach));
                    material.SetVector(VeinGlowId, new Vector4(blood.VeinGlow, 0f, 0f, 0f));
                    material.SetColor(VeinColorId, veinColor);
                    material.SetVector(ThickId, new Vector4(blood.Thin, blood.AtHit, blood.AtZoneEdge, blood.Clots));
                    material.SetVector(Thick2Id, new Vector4(blood.AtLid, blood.AtOuterEdge, blood.ClearStreaks, 0f));
                    material.SetVector(AbsorbId, absorb);
                    material.SetVector(AbsorbDarkId, Absorb(blood.DarkColor));
                    material.SetVector(VeinId, new Vector4(blood.Vessels, blood.DripThickness, blood.Pulse, blood.PulsePerSecond));
                    material.SetFloat(MurkId, blood.Murk);
                    material.SetColor(MurkColorId, blood.MurkColor);
                    material.SetVector(BlackId, new Vector4(effect.BlackFromTo.x, effect.BlackFromTo.y, 0f, 0f));
                    material.SetFloat(DripCountId, blood.Drips);
                    material.SetVectorArray(DripsId, m_Drips);
                    material.SetVectorArray(DripTimeId, m_DripTimes);
                    material.SetVectorArray(RaysId, m_Rays);
                }
            }

            public void Tick(float clipTime, float blackTo)
            {
                if (IsDone)
                {
                    return;
                }

                float t = clipTime - HitTime;

                if (t < 0f)
                {
                    SetVisible(false);
                    return;
                }

                if (t >= blackTo)
                {
                    // совсем почернело - обычное чёрное той же формы, дорогой шейдер больше не нужен
                    SetVisible(false);

                    if (Black != null)
                    {
                        Black.color = Color.black;
                    }

                    IsDone = true;
                    return;
                }

                SetVisible(true);
                m_GlowMaterial.SetFloat(TimeId, t);
                m_FilmMaterial.SetFloat(TimeId, t);
            }

            public void SetVisible(bool isVisible)
            {
                if (m_Glow == null || m_IsVisible == isVisible)
                {
                    return;
                }

                m_IsVisible = isVisible;
                m_Glow.enabled = isVisible;
                m_Film.enabled = isVisible;
            }

            public void DestroyMaterials()
            {
                Destroy(ref m_GlowMaterial);
                Destroy(ref m_FilmMaterial);
            }

            public void DestroyTextures()
            {
                Destroy(ref m_Vessels);
                m_VesselsCount = -1;
                m_VesselsReach = -1f;
            }

            private static RawImage CreateImage(RectTransform root, string objectName)
            {
                var go = new GameObject(objectName, typeof(RectTransform), typeof(RawImage));
                go.transform.SetParent(root, false);
                var image = go.GetComponent<RawImage>();
                image.color = Color.white;
                image.raycastTarget = false;
                image.enabled = false;
                return image;
            }

            private static void Place(RawImage image, Rect rect)
            {
                var transform = image.rectTransform;
                transform.anchorMin = rect.min;
                transform.anchorMax = rect.max;
                transform.offsetMin = Vector2.zero;
                transform.offsetMax = Vector2.zero;
            }

            // Цвет тонкого слоя -> поглощение на единицу густоты по каналам (закон Бугера - Ламберта).
            private static Vector4 Absorb(Color color)
            {
                return new Vector4(-Mathf.Log(Mathf.Max(0.001f, color.r)), -Mathf.Log(Mathf.Max(0.001f, color.g)),
                    -Mathf.Log(Mathf.Max(0.001f, color.b)), 0f);
            }

            private static float Next(System.Random random) => (float)random.NextDouble();

            private static float Range(System.Random random, float min, float max) => min + Next(random) * (max - min);

            private static float Frac(float value) => value - Mathf.Floor(value);
        }
    }
}
