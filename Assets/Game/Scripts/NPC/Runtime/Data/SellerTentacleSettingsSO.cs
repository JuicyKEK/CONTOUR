using System;
using UnityEngine;

namespace Game.Scripts.NPC.Runtime.Data
{
    /// <summary>
    /// Настройки щупалец продавщицы «как осьминог» (SellerTentacleView на её модели).
    /// Числа кожи и стеллажей заполняет запекание в редакторе (bake_tentacle_settings через SerializedObject: из LeopardSeller.prefab,
    /// его меша и сцены магазина - так же, как пробный стенд); руками здесь меняются только времена, порог лица и клип позы тела.
    /// Числа кожи - в метрах мира при масштабе охоты, при котором запекали (BakeBoneScale); при другом масштабе вид их пересчитывает.
    /// </summary>
    [CreateAssetMenu(menuName = "NPC/Seller Tentacle Settings", fileName = "SellerTentacleSettings")]
    public class SellerTentacleSettingsSO : ScriptableObject
    {
        [Serializable]
        public struct LaneRack
        {
            [Tooltip("Имя линии верха стеллажа (NpcShelfLane).")]
            public string Lane;

            [Tooltip("Коробка стеллажа под этой линией (мир, при запекании).")]
            public Bounds Rack;

            [Tooltip("Середина линии при запекании: линию передвинули - вид сдвигает коробку на ту же разницу и предупреждает.")]
            public Vector3 LaneMid;

            [Tooltip("Направление линии при запекании (по горизонтали).")]
            public Vector3 LaneDir;
        }

        [Serializable]
        public struct BranchSkin
        {
            [Tooltip("Ветка: TC, TD, TG, TI, TP, TU.")]
            public string Name;

            [Tooltip("Номер кости в ветке, с которой начинается концевой кусок (Hand/Foot).")]
            public int EndPiece;

            [Tooltip("Кость дальней точки кожи концевого куска.")]
            public string FarBone;

            [Tooltip("Эта точка в системе той кости.")]
            public Vector3 FarLocal;

            [Tooltip("Радиусы кожи кусков ветки 1..EndPiece+1 (м, с запасом); [0] не используется.")]
            public float[] Radius;
        }

        [Header("Переходы клип <-> щупальца")]
        [Tooltip("За сколько секунд щупальца забирают тело у клипа (вес 0 -> 1).")]
        [SerializeField, Min(0.01f)] private float m_FadeInSeconds = 0.45f;

        [Tooltip("Отдают тело клипу (вес 1 -> 0) не быстрее этого (с).")]
        [SerializeField, Min(0.01f)] private float m_FadeOutMinSeconds = 0.15f;

        [Tooltip("Отдают по отставанию тела от охоты L: T = max(мин; 1,5 * L / (60 * шаг)), шаг - добавка к шагу таза за кадр при 60 к/с (м).")]
        [SerializeField, Min(0.005f)] private float m_FadeOutStepPerFrame = 0.065f;

        [Tooltip("Потолок отдачи перед прыжком (с): до взлёта вес обязан стать 0, замах Pounce_Start - 0,40 с.")]
        [SerializeField, Min(0.01f)] private float m_FadeOutMaxPounce = 0.38f;

        [Tooltip("Отдача перед прыжком не быстрее этого (с), но не дольше потолка - к взлёту вес 0.")]
        [SerializeField, Min(0.01f)] private float m_FadeOutMinPounce = 0.35f;

        [Tooltip("Отдача перед свешиванием HangIn не быстрее этого (с): руки перекидываются в позу клипа плавно.")]
        [SerializeField, Min(0.01f)] private float m_FadeOutMinHang = 0.8f;

        [Tooltip("Потолок отдачи перед свешиванием HangIn (с).")]
        [SerializeField, Min(0.01f)] private float m_FadeOutMaxHang = 1.0f;

        [Tooltip("Потолок отдачи в остальных фазах (с).")]
        [SerializeField, Min(0.01f)] private float m_FadeOutMaxOther = 0.3f;

        [Header("Быстрая охота (заказ владельца 26.12)")]
        [Tooltip("Включено: охота быстрее в Hunt Tempo раз (бег, переходы, повороты - охота, аниматор и решатель вместе), вместо свешивания - " +
                 "ожидание на верху стеллажа в стойке щупалец, быстрый замах и полёт, после приземления - подтягивание к игроку. " +
                 "Выключено - охота как была (числа прыжка - из сцены). Действует при режиме вида «Щупальца»; меняется до запуска сцены.")]
        [SerializeField] private bool m_FastHunt;

        [Tooltip("Во столько раз быстрее идёт охота: бег по линии, переходы, повороты, выход из угла, подъём после промаха. " +
                 "Не ускоряются: ожидание в углу, убийство, полёт прыжка (свои числа), отскок при промахе, физика свободных щупалец.")]
        [SerializeField, Min(1f)] private float m_HuntTempo = 2.2f;

        [Tooltip("Замах Pounce_Start играется за столько секунд (быстрее клипа, не обрезается): от решения прыгнуть до взлёта.")]
        [SerializeField, Min(0.05f)] private float m_PounceStartSeconds = 0.17f;

        [Tooltip("Полёт прыжка (с) - вместо Pounce Flight Seconds из сцены; клип полёта играется быстрее во столько же раз.")]
        [SerializeField, Min(0.05f)] private float m_PounceFlightSeconds = 0.2f;

        [Tooltip("Ждёт на верху над игроком столько секунд без чистого места - прыгает через силу (вместо Kill Force Seconds из сцены).")]
        [SerializeField, Min(0f)] private float m_WaitForceSeconds = 0.7f;

        [Tooltip("После приземления подтягивается по полу к игроку за столько секунд, потом убийство.")]
        [SerializeField, Min(0.02f)] private float m_LandSlideSeconds = 0.12f;

        [Tooltip("Подтягивание - не дальше этого от места удара (м); стена или стеллаж между ней и игроком - промах, как было.")]
        [SerializeField, Min(0f)] private float m_LandSlideMax = 2f;

        [Tooltip("Подтягивание: места убийства, откуда до игрока (где он будет к концу подтягивания) не дальше этого (м); остаток добирает снос вида.")]
        [SerializeField, Min(0f)] private float m_LandRestMax = 1.3f;

        [Header("Свободные щупальца по физике (заказ владельца 26.12)")]
        [Tooltip("Включено: руки из списка Free Arms не держатся за полки и вместе со всеми ветками висят по физике (тяжесть, инерция, " +
                 "столкновения со стеллажами). Выключено - как было.")]
        [SerializeField] private bool m_FreePhysics;

        [Tooltip("Держатели, которые висят свободно (из TH TQ TO TB TN TA TM; ведущие TE TF держатся всегда).")]
        [SerializeField] private string[] m_FreeArms = { "TB", "TN", "TA", "TM" };

        [Tooltip("Шаг физики (с, настоящее время).")]
        [SerializeField, Min(0.002f)] private float m_PhysStep = 1f / 120f;

        [Tooltip("Тяжесть (м/с²).")]
        [SerializeField, Min(0f)] private float m_PhysGravity = 9.81f;

        [Tooltip("Затухание скорости (доля за секунду).")]
        [SerializeField, Min(0f)] private float m_PhysDamping = 1.2f;

        [Tooltip("Сгиб между соседними костями не больше стольких градусов.")]
        [SerializeField, Range(5f, 90f)] private float m_PhysBendDegrees = 30f;

        [Tooltip("Первая кость отходит от позы бега не больше чем на столько градусов (180 - без предела).")]
        [SerializeField, Range(10f, 180f)] private float m_PhysRootConeDegrees = 180f;

        [Tooltip("Точка цепочки не быстрее этого (м/с) - защита от взрыва физики.")]
        [SerializeField, Min(1f)] private float m_PhysMaxSpeed = 15f;

        [Tooltip("Ближе этого к основанию руки или ветки (м) стеллажи цепочку не толкают: тело сидит в верху стеллажа.")]
        [SerializeField, Min(0f)] private float m_PhysRootClear = 0.45f;

        [Tooltip("Выталкивание точки из стеллажа за один проход не больше этого (м): глубокое касание уходит за несколько шагов, без скачка.")]
        [SerializeField, Min(0.005f)] private float m_PhysPushMax = 0.06f;

        [Tooltip("Затухание качания относительно основания руки или ветки (доля за секунду): после поворота или остановки щупальце " +
                 "быстро снова висит, а не крутится через верх. 0 - без него.")]
        [SerializeField, Min(0f)] private float m_PhysFollowDamping = 2.5f;

        [Tooltip("Кость свободного щупальца поднимается над горизонталью не больше чем на столько градусов: щупальце висит, а не торчит " +
                 "вверх после маха. 90 - без предела.")]
        [SerializeField, Range(0f, 90f)] private float m_PhysRiseDegrees = 10f;

        [Tooltip("Трение о полку: какая доля скорости вдоль поверхности гасится при касании.")]
        [SerializeField, Range(0f, 1f)] private float m_PhysFriction = 0.35f;

        [Tooltip("Проходов по длинам и столкновениям за шаг.")]
        [SerializeField, Range(1, 8)] private int m_PhysIterations = 3;

        [Header("Решатель")]
        [Tooltip("Стоя: хват ведущей держится, если рука и её ветки не ближе этого к линии «глаза игрока - голова» (м).")]
        [SerializeField, Min(0f)] private float m_FaceKeep = 0.18f;

        [Tooltip("Успокоение веток после запуска: шагов по 1/240 с за кадр (пока оно идёт, вес 0).")]
        [SerializeField, Min(1)] private int m_SettlePerFrame = 30;

        [Tooltip("Больше шагов решателя за кадр не делать (длинный кадр): 24 шага = 0,1 с.")]
        [SerializeField, Min(1)] private int m_MaxStepsPerFrame = 24;

        [Tooltip("Поза тела, когда его ведут щупальца: клип бега на этой секунде (снимается один раз при запуске вида).")]
        [SerializeField] private AnimationClip m_RunPoseClip;

        [SerializeField, Min(0f)] private float m_RunPoseTime = 0.15f;

        [Header("Стеллажи под линиями охоты (запекание)")]
        [SerializeField] private LaneRack[] m_Racks = Array.Empty<LaneRack>();

        [Header("Кожа (запекание, руками не менять)")]
        [Tooltip("Масштаб костей в мире, при котором запекали (lossyScale первой кости щупалец).")]
        [SerializeField] private float m_BakeBoneScale;

        [Tooltip("Кости отрезков рук и веток с измеренным радиусом кожи.")]
        [SerializeField] private string[] m_SegBones = Array.Empty<string>();

        [Tooltip("Радиус кожи отрезка кости (p85, м).")]
        [SerializeField] private float[] m_SegRadius = Array.Empty<float>();

        [Tooltip("Радиус кожи кисти + подъём (м), руки TE TF TH TQ TO TB TN TA TM.")]
        [SerializeField] private float[] m_HandRadius = Array.Empty<float>();

        [Tooltip("Подъём запястья (м), руки TE TF TH TQ TO TB TN TA TM.")]
        [SerializeField] private float[] m_WristLift = Array.Empty<float>();

        [Tooltip("Радиус капсулы торса (м).")]
        [SerializeField] private float m_TorsoRadius = 0.15f;

        [SerializeField] private BranchSkin[] m_Branches = Array.Empty<BranchSkin>();

        public float FadeInSeconds => m_FadeInSeconds;
        public float FadeOutMinSeconds => m_FadeOutMinSeconds;
        public float FadeOutStepPerFrame => m_FadeOutStepPerFrame;
        public float FadeOutMaxPounce => m_FadeOutMaxPounce;
        public float FadeOutMinPounce => m_FadeOutMinPounce;
        public float FadeOutMinHang => m_FadeOutMinHang;
        public float FadeOutMaxHang => m_FadeOutMaxHang;
        public float FadeOutMaxOther => m_FadeOutMaxOther;
        public bool FastHunt => m_FastHunt;
        public float HuntTempo => m_HuntTempo;
        public float PounceStartSeconds => m_PounceStartSeconds;
        public float PounceFlightSeconds => m_PounceFlightSeconds;
        public float WaitForceSeconds => m_WaitForceSeconds;
        public float LandSlideSeconds => m_LandSlideSeconds;
        public float LandSlideMax => m_LandSlideMax;
        public float LandRestMax => m_LandRestMax;
        public bool FreePhysics => m_FreePhysics;
        public string[] FreeArms => m_FreeArms;
        public float PhysStep => m_PhysStep;
        public float PhysGravity => m_PhysGravity;
        public float PhysDamping => m_PhysDamping;
        public float PhysBendDegrees => m_PhysBendDegrees;
        public float PhysRootConeDegrees => m_PhysRootConeDegrees;
        public float PhysFriction => m_PhysFriction;
        public float PhysMaxSpeed => m_PhysMaxSpeed;
        public float PhysRootClear => m_PhysRootClear;
        public float PhysPushMax => m_PhysPushMax;
        public float PhysFollowDamping => m_PhysFollowDamping;
        public float PhysRiseDegrees => m_PhysRiseDegrees;
        public int PhysIterations => m_PhysIterations;
        public float FaceKeep => m_FaceKeep;
        public int SettlePerFrame => m_SettlePerFrame;
        public int MaxStepsPerFrame => m_MaxStepsPerFrame;
        public AnimationClip RunPoseClip => m_RunPoseClip;
        public float RunPoseTime => m_RunPoseTime;
        public float BakeBoneScale => m_BakeBoneScale;
        public float TorsoRadius => m_TorsoRadius;
        public int RackCount => m_Racks.Length;

        /// <summary>Запечено и цело.</summary>
        public bool IsBaked => m_BakeBoneScale > 0f && m_SegBones.Length == m_SegRadius.Length && m_HandRadius.Length == 9 && m_WristLift.Length == 9 &&
                               m_Branches.Length > 0 && m_Racks.Length > 0;

        public float HandRadius(int arm) => m_HandRadius[arm];
        public float WristLift(int arm) => m_WristLift[arm];
        public LaneRack Rack(int index) => m_Racks[index];

        /// <summary>Радиус кожи отрезка кости по имени; не измерен - 0.</summary>
        public float SegRadius(string bone)
        {
            for (int i = 0; i < m_SegBones.Length; i++)
            {
                if (m_SegBones[i] == bone)
                {
                    return m_SegRadius[i];
                }
            }

            return 0f;
        }

        /// <summary>Кожа ветки по имени (TC, TD...); нет - false.</summary>
        public bool TryGetBranch(string name, out BranchSkin branch)
        {
            for (int i = 0; i < m_Branches.Length; i++)
            {
                if (m_Branches[i].Name == name)
                {
                    branch = m_Branches[i];
                    return true;
                }
            }

            branch = default;
            return false;
        }
    }
}
