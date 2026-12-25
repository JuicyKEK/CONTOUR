using System.Collections.Generic;
using Game.Scripts.Contracts;
using Game.Scripts.NPC.Behaviours.Fearful.Controllers;
using Game.Scripts.NPC.Behaviours.LeopardSeller.View;
using Game.Scripts.NPC.Runtime.Controllers;
using Game.Scripts.NPC.Runtime.Data;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.Fearful.View
{
    /// <summary>
    /// Кровь, когда игрок разрывает двойняшек (слова владельца через координатора: «когда игрок разделяет двойняшек можешь
    /// добавить побольше мяса, крови, и кровоподтеков?»). Три части, все по секунде разрыва (NpcTearApartBehaviour.TearTime):
    ///  1. капли из ран (TwinsTearBloodSO.Wounds) - тот же KillBloodSpray, что у продавщицы; у самых глаз игрока капли не
    ///     видны (Eye Clear Radius) - разрез и ключ не закрываются; Amount уменьшает и частоту, и предел капель;
    ///  2. лужа под телом (TwinsBloodPool): на настоящем полу, растёт по секундам, у мёртвого тела - полная; после загрузки
    ///     с мёртвыми двойняшками - сразу полная и без капель; нет пола - лужи нет, без ошибки;
    ///  3. кровь на перчатке (TearGloveBlood) - только у рук разрыва, с Glove From Seconds; руки пропали - пропала и она.
    /// Поведение не меняется, только читается (как у TwinsEyeGlowView): вид - на корне модели (префаб Medpunkt_10), разрыв и
    /// смерть - на объекте над ней. Считается в LateUpdate, как у SellerKillBloodView: кости ставят аниматоры, иначе кровь
    /// отставала бы от раны на кадр. В сохранение ничего не идёт.
    /// </summary>
    [JDIMonoController]
    public class TwinsTearBloodView : MonoBehaviour, ISequence
    {
        [Tooltip("Числа крови разрыва: раны, вид капель, лужа, перчатка (из выгрузки модели).")]
        [SerializeField] private TwinsTearBloodSO m_Blood;

        [Header("Капли")]
        [Tooltip("Материал нитей и капель - как у продавщицы (KillBlood_Drop).")]
        [SerializeField] private Material m_DropMaterial;

        [Tooltip("Материал брызг на полу - как у продавщицы (KillBlood_Splat).")]
        [SerializeField] private Material m_SplatMaterial;

        [Tooltip("Сколько капель: 1 - как в числах; 0.5 - вдвое меньше и частота, и предел (если кровь дорога по времени кадра).")]
        [SerializeField, Range(0.1f, 1f)] private float m_Amount = 1f;

        [Tooltip("Предел нитей одновременно (при Amount 1).")]
        [SerializeField, Min(10)] private int m_MaxStrands = 700;

        [Tooltip("Предел мелких капель одновременно (при Amount 1).")]
        [SerializeField, Min(10)] private int m_MaxSpecks = 2200;

        [Tooltip("Капли ближе этого к камере не видны (м): у самых глаз они закрывали бы разрез и ключ.")]
        [SerializeField, Min(0f)] private float m_EyeClearRadius = 0.2f;

        [Header("Лужа")]
        [Tooltip("Меш лужи (BloodPuddle_Quad проекта).")]
        [SerializeField] private Mesh m_PoolMesh;

        [Tooltip("Материал лужи (BloodPuddle проекта).")]
        [SerializeField] private Material m_PoolMaterial;

        [Tooltip("На сколько лужа выше пола (м) - чтобы не мерцать с ним.")]
        [SerializeField, Min(0f)] private float m_PoolLift = 0.004f;

        [Tooltip("Места под лужу меньше этого радиуса (м) - лужи нет.")]
        [SerializeField, Min(0f)] private float m_PoolMinRadius = 0.05f;

        [Tooltip("Пол круче этого (y нормали меньше) - лужи нет.")]
        [SerializeField, Range(0f, 1f)] private float m_PoolMinFloorUp = 0.8f;

        [Tooltip("Край лужи не ближе этого (м) к ключу, если тот лежит на полу.")]
        [SerializeField, Min(0f)] private float m_PoolKeyGap = 0.03f;


        [Header("Перчатка")]

        [Tooltip("Имя рендерера рук, чьи кости и bindposes у слоя крови.")]
        [SerializeField] private string m_ArmsRendererName = "Arms";

        [Tooltip("Меш слоя крови на перчатке (GloveBlood).")]
        [SerializeField] private Mesh m_GloveMesh;

        [Tooltip("Материал слоя крови (URP Lit Transparent).")]
        [SerializeField] private Material m_GloveMaterial;

        [Tooltip("Насколько слой крови выше перчатки по нормалям (м), сверх выгрузки. 0 - как в выгрузке; мерцает - поднять.")]
        [SerializeField, Min(0f)] private float m_GloveSurfaceLift;

        // Тело сдвинулось от места, где мерили лужу, больше этого (м или градусов) - мерить заново (после загрузки тело встаёт
        // на сохранённое место позже, чем приходит смерть).
        private const float ReplaceDistance = 0.05f;
        private const float ReplaceAngle = 5f;

        private NpcTearApartBehaviour m_Tear;
        private INpcDeathState m_Death;
        private Transform m_NpcRoot;
        private KillBloodSpray m_Spray;
        private TwinsBloodPool m_Pool;
        private TearGloveBlood m_Glove;
        private INpcTearKey m_KeySource;
        private GameObject m_Hands;
        private NpcKillBloodSpurt[] m_Wounds = System.Array.Empty<NpcKillBloodSpurt>();
        private readonly List<Transform> m_WoundBones = new();
        private NpcKillBloodLook m_Look;
        private ParticleSystem.Particle[] m_Particles;
        private readonly CompositeDisposable m_Disposables = new();
        private bool m_IsTearing;
        private bool m_IsPoolPlaced;
        private bool m_IsPoolFull;
        private Vector3 m_PlacedRootPosition;
        private Quaternion m_PlacedRootRotation;

        /// <summary>Идёт кровь разрыва (для отладки и проверок).</summary>
        public bool IsTearing => m_IsTearing;

        /// <summary>Капли (для проверок и замера времени кадра).</summary>
        public KillBloodSpray Spray => m_Spray;

        /// <summary>Лужа (для проверок).</summary>
        public TwinsBloodPool Pool => m_Pool;

        /// <summary>Кровь на перчатке (для проверок).</summary>
        public TearGloveBlood Glove => m_Glove;

        private float ModelScale => transform.lossyScale.y;

        public void MethodInit()
        {
        }

        public void MethodStart()
        {
            m_Tear = GetComponentInParent<NpcTearApartBehaviour>(true);
            m_Death = GetComponentInParent<INpcDeathState>(true);
            var npc = GetComponentInParent<NpcController>(true);
            m_NpcRoot = npc != null ? npc.transform : transform;
            // Вид стоит в префабе модели, руки и ключ - в сцене: их отдают разрыв (INpcTearKey) и вид рук (INpcTearHands) над ним.
            m_KeySource = GetComponentInParent<INpcTearKey>(true);
            var handsSource = GetComponentInParent<INpcTearHands>(true);
            m_Hands = handsSource?.TearHands;

            var missing = new List<string>();
            if (m_Blood == null) missing.Add("числа крови (Blood)");
            if (m_Tear == null) missing.Add("разрыв (NpcTearApartBehaviour) над видом");
            if (m_KeySource == null) missing.Add("ключ разрыва (INpcTearKey) над видом");
            if (handsSource == null) missing.Add("вид рук разрыва (INpcTearHands) над видом");
            else if (m_Hands == null) missing.Add("модель рук у вида рук разрыва (PlayerHandsTearView, Hands)");
            if (missing.Count > 0)
            {
                Debug.LogWarning($"[NPC] '{name}': у TwinsTearBloodView нет: {string.Join(", ", missing)} - разрыв идёт без крови.", this);
                return;
            }

            if (m_PoolMesh != null && m_PoolMaterial != null)
            {
                m_Pool = new TwinsBloodPool(transform, m_PoolMesh, m_PoolMaterial);
                m_Pool.Ignore(m_NpcRoot);
                m_Pool.Ignore(m_Hands.transform);
            }

            m_Tear.Phase
                .Subscribe(OnPhaseChanged)
                .AddTo(m_Disposables);

            if (m_Death != null)
            {
                // Мертва, а разрыва в этой игре не было - загрузили сохранение: лужа сразу полная, капель нет.
                m_Death.IsDead
                    .Where(isDead => isDead && m_Tear.Phase.CurrentValue == NpcTearPhase.None)
                    .Take(1)
                    .Subscribe(_ => ShowFullPool())
                    .AddTo(m_Disposables);
            }
        }

        private void OnPhaseChanged(NpcTearPhase phase)
        {
            if (phase == NpcTearPhase.Tearing)
            {
                BeginTear();
            }
            else if (phase == NpcTearPhase.Done)
            {
                FinishTear();
            }
        }

        private void BeginTear()
        {
            m_IsTearing = true;
            m_IsPoolPlaced = false;
            m_IsPoolFull = false;
            m_Wounds = m_Blood.Wounds;
            m_WoundBones.Clear();

            foreach (var wound in m_Wounds)
            {
                var root = wound.Owner == NpcKillBloodBoneOwner.PlayerDummy ? (m_Hands != null ? m_Hands.transform : null) : transform;
                var bone = wound.IsSet && root != null ? FindChild(root, wound.Bone) : null;

                if (wound.IsSet && bone == null)
                {
                    Debug.LogWarning($"[NPC] '{name}': кость раны '{wound.Bone}' ({wound.Name}) не найдена - из неё крови нет.", this);
                }

                m_WoundBones.Add(bone);
            }

            EnsureSpray();

            if (m_Spray != null)
            {
                m_Spray.Apply(m_Look);
                // Пол для брызг до обмера лужи - под корнем модели; обмер лужи ставит настоящий.
                m_Spray.PlaceFloor(transform.position);
                m_Spray.Begin();
            }

            if (m_Glove == null && m_Hands != null && m_GloveMesh != null && m_GloveMaterial != null)
            {
                m_Glove = new TearGloveBlood(m_Hands, m_ArmsRendererName, m_GloveMesh, m_GloveMaterial, m_GloveSurfaceLift);
            }

            m_Glove?.SetAlpha(0f);
            m_Pool?.Hide();
        }

        // Разрыв доигран: новых капель нет (летящие долетают), кровь на перчатке ушла с руками, лужа - полная, остаётся с телом.
        private void FinishTear()
        {
            m_IsTearing = false;
            m_Glove?.SetAlpha(0f);
            ShowFullPool();
        }

        // Разрыв прерван (объект выключен - выход в меню, загрузка во время разрыва, выгрузка сцены): всё убрано.
        private void AbortTear()
        {
            m_IsTearing = false;
            m_Spray?.Clear();
            m_Glove?.SetAlpha(0f);
            m_Pool?.Hide();
            m_IsPoolPlaced = false;
            m_IsPoolFull = false;
        }

        private void ShowFullPool()
        {
            if (m_Pool == null)
            {
                return;
            }

            m_IsPoolFull = true;
            PlacePoolIfNeeded();
            m_Pool.SetRadius(m_Blood.PoolFullRadius * ModelScale);

            if (!m_Pool.HasFloor)
            {
                Debug.Log($"[NPC] '{name}': под мёртвыми двойняшками нет пола - лужи нет.", this);
            }
        }

        private void LateUpdate()
        {
            if (m_Blood == null || m_Tear == null)
            {
                return;
            }

            // После загрузки тело встаёт на сохранённое место позже смерти: тело сдвинулось - лужу заново.
            if (m_IsPoolFull && m_IsPoolPlaced && RootMoved())
            {
                m_IsPoolPlaced = false;
                ShowFullPool();
            }

            if (m_IsTearing)
            {
                float seconds = m_Tear.TearTime;
                TickWounds(seconds);
                TickGlove(seconds);
                TickPool(seconds);
            }

            ClearEye();
        }

        private void TickWounds(float seconds)
        {
            if (m_Spray == null)
            {
                return;
            }

            float deltaTime = Time.deltaTime;

            for (int i = 0; i < m_Wounds.Length; i++)
            {
                var bone = m_WoundBones[i];

                if (bone == null)
                {
                    continue;
                }

                var wound = m_Wounds[i];
                // Смещение - в осях и единицах кости (как в FBX): с масштабом модели оно растёт вместе с телом.
                var position = bone.TransformPoint(wound.Offset);
                var direction = bone.TransformDirection(wound.LocalDirection);
                m_Spray.Tick(i, wound, m_Look, position, direction, seconds, deltaTime);
            }
        }

        private void TickGlove(float seconds)
        {
            if (m_Glove == null)
            {
                return;
            }

            float from = m_Blood.GloveFromSeconds;
            float fade = m_Blood.GloveFadeSeconds;
            float alpha = seconds < from ? 0f : fade > 0f ? Mathf.Clamp01((seconds - from) / fade) : 1f;
            m_Glove.SetAlpha(alpha);
        }

        private void TickPool(float seconds)
        {
            if (m_Pool == null)
            {
                return;
            }

            float radius = m_Blood.PoolRadiusAt(seconds) * ModelScale;

            if (radius <= 0f)
            {
                return;
            }

            PlacePoolIfNeeded();
            m_Pool.SetRadius(radius);
        }

        // Лужа меряется, когда впервые нужна (тело уже там, где его рвут); пол под ней - и пол для брызг.
        private void PlacePoolIfNeeded()
        {
            if (m_Pool == null || m_IsPoolPlaced)
            {
                return;
            }

            m_IsPoolPlaced = true;
            m_PlacedRootPosition = transform.position;
            m_PlacedRootRotation = transform.rotation;
            var centre = transform.TransformPoint(m_Blood.PoolCentre);
            float maxRadius = m_Blood.PoolFullRadius * ModelScale;

            // ключ берётся сейчас: он мог уже уйти в инвентарь (тогда его нет) или лежать на полу после загрузки
            var key = m_KeySource.TearKey;
            if (key != null) m_Pool.Ignore(key.transform);
            var keyRenderer = key != null ? key.GetComponentInChildren<Renderer>(true) : null;
            if (m_Pool.Place(centre, maxRadius, m_PoolMinRadius, m_PoolLift, m_PoolMinFloorUp, keyRenderer, m_PoolKeyGap))
            {
                m_Spray?.PlaceFloor(m_Pool.Point);
            }
        }

        private bool RootMoved()
        {
            return (transform.position - m_PlacedRootPosition).sqrMagnitude > ReplaceDistance * ReplaceDistance ||
                   Quaternion.Angle(transform.rotation, m_PlacedRootRotation) > ReplaceAngle;
        }

        // Капли у самых глаз игрока не видны: размер 0 (летят дальше и падают как прежде - брызги не меняются).
        private void ClearEye()
        {
            if (m_Spray == null || m_EyeClearRadius <= 0f)
            {
                return;
            }

            var camera = Camera.main;

            if (camera == null)
            {
                return;
            }

            var eye = camera.transform.position;
            float radius2 = m_EyeClearRadius * m_EyeClearRadius;
            ClearEye(m_Spray.Strands, eye, radius2);
            ClearEye(m_Spray.Specks, eye, radius2);
        }

        private void ClearEye(ParticleSystem system, Vector3 eye, float radius2)
        {
            if (system.particleCount == 0)
            {
                return;
            }

            int size = system.main.maxParticles;

            if (m_Particles == null || m_Particles.Length < size)
            {
                m_Particles = new ParticleSystem.Particle[size];
            }

            int count = system.GetParticles(m_Particles);
            bool isChanged = false;

            for (int i = 0; i < count; i++)
            {
                if (m_Particles[i].startSize > 0f && (m_Particles[i].position - eye).sqrMagnitude < radius2)
                {
                    m_Particles[i].startSize = 0f;
                    isChanged = true;
                }
            }

            if (isChanged)
            {
                system.SetParticles(m_Particles, count);
            }
        }

        private void EnsureSpray()
        {
            if (m_Spray != null || m_DropMaterial == null || m_SplatMaterial == null)
            {
                return;
            }

            m_Spray = new KillBloodSpray(transform, m_DropMaterial, m_SplatMaterial, GetInstanceID());
            m_Look = Scaled(m_Blood.Look, m_Amount);
            var strands = m_Spray.Strands.main;
            strands.maxParticles = Mathf.Max(10, Mathf.RoundToInt(m_MaxStrands * m_Amount));
            var specks = m_Spray.Specks.main;
            specks.maxParticles = Mathf.Max(10, Mathf.RoundToInt(m_MaxSpecks * m_Amount));
        }

        // Меньше капель: частоты и доля мелких капель - в amount раз.
        private static NpcKillBloodLook Scaled(NpcKillBloodLook look, float amount)
        {
            look.SpurtRate *= amount;
            look.ThreadRate *= amount;
            look.DripRate *= amount;
            look.PieceDripRate *= amount;
            look.SpeckShare *= amount;
            return look;
        }

        private static Transform FindChild(Transform root, string childName)
        {
            if (root.name == childName)
            {
                return root;
            }

            for (int i = 0; i < root.childCount; i++)
            {
                var found = FindChild(root.GetChild(i), childName);

                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }

        private void OnDisable()
        {
            if (m_IsTearing)
            {
                AbortTear();
            }
        }

        private void OnDestroy()
        {
            m_Disposables.Dispose();
            m_Glove?.Destroy();
            m_Pool?.Destroy();
        }
    }
}
