using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.PoolManager
{
    /// <summary>
    /// Числа PoolManager, управляющего бассейном (PoolManagerBehaviour). Скорости на суше, дальность захвата и время, через
    /// которое он бросает погоню, - в типе бота (NpcTypeDefinitionSO), здесь - только то, чего у типа нет.
    /// Клипы: по полю на действие. Аниматор PoolManager_Pool.controller собран из этих полей (состояния - в скобках):
    /// новый клип - положить в поле и пересобрать аниматор (relink.cs в папке HUNT), код не меняется.
    /// </summary>
    [CreateAssetMenu(menuName = "NPC/PoolManager Settings", fileName = "PoolManagerSettings")]
    public class PoolManagerSettingsSO : ScriptableObject
    {
        [Header("Клипы (состояние аниматора - в скобках)")]
        [Tooltip("Ходит по суше (Prowl): ход на кулаках.")]
        [SerializeField] private AnimationClip m_Prowl;
        [Tooltip("С какой скорости, м/с, клип Prowl идёт без скольжения ног (родная скорость клипа).")]
        [SerializeField, Min(0.05f)] private float m_ProwlClipSpeed = 1.38f;
        [Tooltip("Идёт на звук и гонится (Rush): галоп.")]
        [SerializeField] private AnimationClip m_Rush;
        [Tooltip("Родная скорость клипа Rush, м/с.")]
        [SerializeField, Min(0.05f)] private float m_RushClipSpeed = 3.46f;
        [Tooltip("Плывёт (Swim_Loop): кроль.")]
        [SerializeField] private AnimationClip m_SwimLoop;
        [Tooltip("Родная скорость клипа Swim_Loop, м/с.")]
        [SerializeField, Min(0.05f)] private float m_SwimClipSpeed = 1.6f;
        [Tooltip("Клип ходьбы и бега играется быстрее родного не больше чем во столько раз (иначе ноги мельтешат); медленнее - " +
                 "сколько нужно.")]
        [SerializeField, Min(1f)] private float m_MaxClipSpeedUp = 1.3f;
        [Tooltip("То же для плавания (Swim_Loop): быстрее родного не больше чем во столько раз, и при 4 м/с, и при броске 7 м/с - " +
                 "руки не мельтешат, скольжение в воде не видно.")]
        [SerializeField, Min(1f)] private float m_MaxSwimClipSpeedUp = 2.5f;
        [Tooltip("Держится на воде (Swim_Idle).")]
        [SerializeField] private AnimationClip m_SwimIdle;
        [Tooltip("Прислушивается на суше, голова рывком к плечам (Listen, 1,2 с): спокойный впервые услышал игрока и ещё не видит - " +
                 "замирает на клип, потом идёт на звук. Знак игроку: замри или уходи.")]
        [SerializeField] private AnimationClip m_Listen;
        [Tooltip("Удар рукой из воды (Swim_Reach): 0,2-0,95 с знак (поднимается по грудь, заносит руку), 1,13 с удар.")]
        [SerializeField] private AnimationClip m_SwimReach;
        [Tooltip("Вылезает из пустой чаши (Climb_Out), дно на 2,2 м ниже борта: начало - на дне у стенки, конец - на точке Climb " +
                 "Out Point. Пусто - бот просто переносится на точку.")]
        [SerializeField] private AnimationClip m_ClimbOut;
        [Tooltip("То же для дна на 1,4 м ниже борта (Climb_Out_Low).")]
        [SerializeField] private AnimationClip m_ClimbOutLow;
        [Tooltip("Дно у стенки под Climb Out Point ниже борта на столько метров и больше - Climb_Out, меньше - Climb_Out_Low.")]
        [SerializeField, Min(0f)] private float m_ClimbOutLowFromDepth = 1.8f;
        [Tooltip("Бьёт в дверь сауны изнутри (Door_Bang), по кругу; полотно в 0,66 м перед корнем, удары 0,22 / 0,50 / 0,78 / 1,42 с.")]
        [SerializeField] private AnimationClip m_DoorBang;
        [Tooltip("Высыхает и падает (Dry_Collapse); тело лежит в последнем кадре, голова в 0,78 м слева от корня.")]
        [SerializeField] private AnimationClip m_DryCollapse;
        [Tooltip("Шарит рукой по полу там, где потерял игрока (Grope).")]
        [SerializeField] private AnimationClip m_Grope;

        [Header("Вода")]
        [Tooltip("Корень модели выше поверхности воды на столько метров (в клипах плавания вода на −0,35 от корня).")]
        [SerializeField] private float m_RootAboveWater = 0.35f;
        [Tooltip("Плывёт только там, где вода не мельче этого, м (по лучу вниз до дна). При сливе уходит к глубокому краю.")]
        [SerializeField, Min(0f)] private float m_MinSwimDepth = 0.8f;
        [Tooltip("Корень не ближе этого к стенкам чаши, м. В клипах у борта (Swim_Reach и другие) край борта - в 0,55 м перед корнем.")]
        [SerializeField, Min(0f)] private float m_SwimWallMargin = 0.55f;
        [Tooltip("Плывёт спокойно, м/с.")]
        [SerializeField, Min(0.1f)] private float m_CalmSwimSpeed = 1.5f;
        [Tooltip("Плывёт на звук и к игроку у края, м/с.")]
        [SerializeField, Min(0.1f)] private float m_FastSwimSpeed = 4f;
        [Tooltip("Игрок в воде глубже Deep Player Depth: плывёт к нему с этой скоростью, м/с, без слуха и без знака, и хватает.")]
        [SerializeField, Min(0.1f)] private float m_DeepPlayerSwimSpeed = 7f;
        [Tooltip("Игрок в воде: поверхность воды выше его ног больше чем на столько метров. Мельче (ступени) - безопасно, пока " +
                 "управляющий его не услышал.")]
        [SerializeField, Min(0f)] private float m_DeepPlayerDepth = 0.5f;
        [Tooltip("Поворачивается в воде, градусов в секунду.")]
        [SerializeField, Min(1f)] private float m_SwimTurnSpeed = 240f;
        [Tooltip("Спокойно плавая, на каждой точке держится на воде столько секунд: от.")]
        [SerializeField, Min(0f)] private float m_DriftPauseMin = 1.5f;
        [Tooltip("... до.")]
        [SerializeField, Min(0f)] private float m_DriftPauseMax = 4f;
        [Tooltip("Доплыв на звук к краю, ждёт и слушает столько секунд, потом плывёт спокойно.")]
        [SerializeField, Min(0f)] private float m_EdgeWatchSeconds = 4f;
        [Tooltip("Вылезает (Climb_Out): клип начинается на дне на столько метров позади корня (Climb Out Point). Перед клипом он " +
                 "стоит там у стенки, иначе прыгнет.")]
        [SerializeField, Min(0f)] private float m_ClimbOutStartBehind = 1.57f;
        [Tooltip("Вода слита, а он ещё не у стенки: идёт по дну к ней с этой скоростью, м/с (клип Prowl или Rush по скорости).")]
        [SerializeField, Min(0.1f)] private float m_BottomWalkSpeed = 1.4f;

        [Header("Удар рукой из воды")]
        [Tooltip("Игрок ближе этого к краю чаши (м по полу) и услышан - управляющий подплывает и бьёт рукой.")]
        [SerializeField, Min(0f)] private float m_ReachEdgeDistance = 2f;
        [Tooltip("Длина руки в ударе по полу: от корня управляющего до игрока, м, при воде на −0,35 от борта. Клип Swim_Reach: " +
                 "край борта в 0,55 м перед корнем, рука достаёт на 2,0 м за край - всего 2,55. Ниже вода - по полу достаёт меньше " +
                 "(считается по высоте).")]
        [SerializeField, Min(0f)] private float m_ArmLength = 2.55f;
        [Tooltip("Бьёт только точно напротив игрока: у стенки, дальше этого (м по полу) от точки напротив услышанного игрока - " +
                 "сначала доплывает туда.")]
        [SerializeField, Min(0.05f)] private float m_OppositeTolerance = 0.35f;
        [Tooltip("В ударе до этой секунды (конец знака) доворачивается за игроком, потом ось удара не меняется.")]
        [SerializeField, Min(0f)] private float m_AimUntilSecond = 0.95f;
        [Tooltip("Полоса удара рукой: в каждую сторону от оси, м (клип Swim_Reach - около 0,2).")]
        [SerializeField, Min(0f)] private float m_StrikeHalfWidth = 0.2f;
        [Tooltip("Полтолщины игрока, м: игрок задет, если его середина не дальше Strike Half Width + этого от оси.")]
        [SerializeField, Min(0f)] private float m_PlayerRadius = 0.3f;
        [Tooltip("Через сколько секунд от начала удара (Swim_Reach) рука там, где хватает: игрок ещё в досягаемости - убийство.")]
        [SerializeField, Min(0f)] private float m_StrikeHitSecond = 1.13f;
        [Tooltip("Сколько длится удар целиком, с (длина Swim_Reach); промах - потом снова плывёт.")]
        [SerializeField, Min(0f)] private float m_StrikeSeconds = 2.5f;
        [Tooltip("Тихий игрок стоит у края (ближе Reach Edge Distance) дольше стольких секунд, а управляющий ближе Edge Sense " +
                 "Distance - это тоже «услышал»: стоять у края долго нельзя.")]
        [SerializeField, Min(0f)] private float m_EdgeLingerSeconds = 3f;
        [Tooltip("См. Edge Linger Seconds, м по полу.")]
        [SerializeField, Min(0f)] private float m_EdgeSenseDistance = 7f;

        [Header("Хватает игрока в воде")]
        [Tooltip("Игрок, который сам зашёл в воду, - клип Kill_PoolManager (у Kill_FromWater нет борта): игрок в нём на столько " +
                 "метров перед корнем. Хватает, доплыв на это расстояние.")]
        [SerializeField, Min(0.1f)] private float m_DeepKillDistance = 1.7f;
        [Tooltip("Голова в Kill_PoolManager не ниже стольких метров над корнем: корень на дне, но не ниже, чем нужно, чтобы лицо " +
                 "было над водой.")]
        [SerializeField, Min(0f)] private float m_DeepKillFaceHeight = 1.06f;
        [Tooltip("Лицо выше воды на столько метров (см. Deep Kill Face Height).")]
        [SerializeField] private float m_DeepKillFaceAboveWater = 0.05f;

        [Header("Слух и зрение")]
        [Tooltip("Слышит обычный шаг ближе этого, м по полу.")]
        [SerializeField, Min(0f)] private float m_WalkHearDistance = 7f;
        [Tooltip("Слышит шаг вприсядку ближе этого, м.")]
        [SerializeField, Min(0f)] private float m_CrouchHearDistance = 1.2f;
        [Tooltip("Слышит бег ближе этого, м (шум игрока может быть и громче - тогда по нему).")]
        [SerializeField, Min(0f)] private float m_SprintHearDistance = 16f;
        [Tooltip("Слышит приземление после прыжка ближе этого, м.")]
        [SerializeField, Min(0f)] private float m_LandingHearDistance = 10f;
        [Tooltip("Звук выше или ниже его корня больше чем на столько метров - с другого этажа, не слышит. Вода в чаше ниже борта " +
                 "до 2,2 м.")]
        [SerializeField, Min(0f)] private float m_FloorHeight = 3f;
        [Tooltip("Почти слепой: видит стоящего игрока ближе этого, м, в любую сторону, если между ними пусто. Присевшего не видит. " +
                 "Зрение типа бота (View Distance) держать таким же.")]
        [SerializeField, Min(0f)] private float m_NearSightDistance = 2f;
        [Tooltip("Высота глаз над корнем, м.")]
        [SerializeField, Min(0f)] private float m_EyeHeight = 1.2f;

        [Header("Суша")]
        [Tooltip("Ходит между точками суши (Land Points), на каждой стоит столько секунд: от.")]
        [SerializeField, Min(0f)] private float m_RoamPauseMin = 1f;
        [Tooltip("... до.")]
        [SerializeField, Min(0f)] private float m_RoamPauseMax = 3f;
        [Tooltip("К приманке (радио) подходит на столько метров и стоит у неё.")]
        [SerializeField, Min(0.1f)] private float m_LureStopDistance = 1.2f;
        [Tooltip("Игрок в пустой чаше: спокойный управляющий не останавливается ближе этого к выходам из чаши (Bowl Exits), м.")]
        [SerializeField, Min(0f)] private float m_ExitClearance = 4f;
        [Tooltip("Шарит рукой (Grope): с какой секунды клипа рука на полу и хватает.")]
        [SerializeField, Min(0f)] private float m_GropeCatchFrom = 1f;
        [Tooltip("... по какую секунду.")]
        [SerializeField, Min(0f)] private float m_GropeCatchTo = 5f;
        [Tooltip("Полоса, где шарит рука: вперёд от корня до стольких метров (пальцы в клипе - до 1,45).")]
        [SerializeField, Min(0f)] private float m_GropeReach = 1.45f;
        [Tooltip("... и вбок от оси на столько метров в каждую сторону.")]
        [SerializeField, Min(0f)] private float m_GropeHalfWidth = 0.7f;
        [Tooltip("Listen не чаще раза в столько секунд. В погоне, у радио и в воде не играется.")]
        [SerializeField, Min(0f)] private float m_ListenCooldown = 8f;

        [Header("Сауна")]
        [Tooltip("Заперт и печь включена: бьёт в дверь столько секунд, потом высыхает и падает.")]
        [SerializeField, Min(0f)] private float m_DoorBangSeconds = 20f;
        [Tooltip("Заперт, печь выключена: услышал игрока снаружи - бьёт в дверь, пока слышит, и ещё столько секунд.")]
        [SerializeField, Min(0f)] private float m_BangAfterSoundSeconds = 4f;
        [Tooltip("Полотно двери сауны перед точкой ударов (Sauna Door Point), м (клип Door_Bang: 0,66).")]
        [SerializeField, Min(0f)] private float m_DoorLeafDistance = 0.66f;
        [Tooltip("Двери: точки, где он стоит (ждёт у радио, шарит рукой), не ближе этого к дверям, м - стоя (Idle 1,64 м в ширину) он " +
                 "не встаёт в проёмах 1,5 и 1,3. Через дверь сауны (1,3, впритык) идёт строго по оси проёма: от точки на столько " +
                 "метров перед полотном до точки на столько же за ним.")]
        [SerializeField, Min(0f)] private float m_DoorClearance = 1f;
        [Tooltip("Переход в удары в дверь, с.")]
        [SerializeField, Min(0f)] private float m_DoorBangFade = 0.2f;
        [Tooltip("В проёме двери сауны: корень ближе этого к плоскости полотна (по оси двери, в обе стороны), м. В проёме он не " +
                 "считается ни внутри сауны, ни запертым, а закрытую на него дверь сразу распахивает обратно - засов (Lock) на открытую " +
                 "дверь не задвигается. Точка ударов (Sauna Door Point) - в 0,66 от полотна, это уже внутри.")]
        [SerializeField, Min(0f)] private float m_DoorwayHalfDepth = 0.6f;
        [Tooltip("... и вбок от оси двери не дальше стольких метров (проём 1,3 - по 0,65 в каждую сторону).")]
        [SerializeField, Min(0f)] private float m_DoorwayHalfWidth = 0.8f;
        [Tooltip("Где лежит тело после Dry_Collapse: середина коробки от корня, м (x - вправо, z - вперёд). Перед падением место " +
                 "проверяется: занято (полки, печь, дверь) - отступает назад от двери.")]
        [SerializeField] private Vector3 m_CorpseCenter = new(-0.23f, 0.5f, 0.13f);
        [Tooltip("Размер этой коробки, м (труп 2,0 x 1,3 по полу с вытянутой рукой).")]
        [SerializeField] private Vector3 m_CorpseSize = new(2.04f, 0.8f, 1.32f);
        [Tooltip("Место занято - отступает назад на столько метров, и так до Corpse Back Steps раз.")]
        [SerializeField, Min(0.01f)] private float m_CorpseBackStep = 0.15f;
        [Tooltip("См. Corpse Back Step.")]
        [SerializeField, Min(0)] private int m_CorpseBackSteps = 4;

        public AnimationClip Prowl => m_Prowl;
        public float ProwlClipSpeed => m_ProwlClipSpeed;
        public AnimationClip Rush => m_Rush;
        public float RushClipSpeed => m_RushClipSpeed;
        public AnimationClip SwimLoop => m_SwimLoop;
        public float SwimClipSpeed => m_SwimClipSpeed;
        public float MaxClipSpeedUp => m_MaxClipSpeedUp;
        public float MaxSwimClipSpeedUp => m_MaxSwimClipSpeedUp;
        public AnimationClip SwimIdle => m_SwimIdle;
        public AnimationClip Listen => m_Listen;
        public AnimationClip SwimReach => m_SwimReach;
        public AnimationClip ClimbOut => m_ClimbOut;
        public AnimationClip ClimbOutLow => m_ClimbOutLow;
        public float ClimbOutLowFromDepth => m_ClimbOutLowFromDepth;
        public AnimationClip DoorBang => m_DoorBang;
        public AnimationClip DryCollapse => m_DryCollapse;
        public AnimationClip Grope => m_Grope;

        public float RootAboveWater => m_RootAboveWater;
        public float MinSwimDepth => m_MinSwimDepth;
        public float SwimWallMargin => m_SwimWallMargin;
        public float CalmSwimSpeed => m_CalmSwimSpeed;
        public float FastSwimSpeed => m_FastSwimSpeed;
        public float DeepPlayerSwimSpeed => m_DeepPlayerSwimSpeed;
        public float DeepPlayerDepth => m_DeepPlayerDepth;
        public float SwimTurnSpeed => m_SwimTurnSpeed;
        public float DriftPauseMin => m_DriftPauseMin;
        public float DriftPauseMax => Mathf.Max(m_DriftPauseMin, m_DriftPauseMax);
        public float EdgeWatchSeconds => m_EdgeWatchSeconds;
        public float ClimbOutStartBehind => m_ClimbOutStartBehind;
        public float BottomWalkSpeed => m_BottomWalkSpeed;

        public float ReachEdgeDistance => m_ReachEdgeDistance;
        public float ArmLength => m_ArmLength;
        public float OppositeTolerance => m_OppositeTolerance;
        public float AimUntilSecond => m_AimUntilSecond;
        public float StrikeHalfWidth => m_StrikeHalfWidth;
        public float PlayerRadius => m_PlayerRadius;
        public float StrikeHitSecond => m_StrikeHitSecond;
        public float StrikeSeconds => Mathf.Max(m_StrikeHitSecond, m_StrikeSeconds);
        public float EdgeLingerSeconds => m_EdgeLingerSeconds;
        public float EdgeSenseDistance => m_EdgeSenseDistance;

        public float DeepKillDistance => m_DeepKillDistance;
        public float DeepKillFaceHeight => m_DeepKillFaceHeight;
        public float DeepKillFaceAboveWater => m_DeepKillFaceAboveWater;

        public float WalkHearDistance => m_WalkHearDistance;
        public float CrouchHearDistance => m_CrouchHearDistance;
        public float SprintHearDistance => m_SprintHearDistance;
        public float LandingHearDistance => m_LandingHearDistance;
        public float FloorHeight => m_FloorHeight;
        public float NearSightDistance => m_NearSightDistance;
        public float EyeHeight => m_EyeHeight;

        public float RoamPauseMin => m_RoamPauseMin;
        public float RoamPauseMax => Mathf.Max(m_RoamPauseMin, m_RoamPauseMax);
        public float LureStopDistance => m_LureStopDistance;
        public float ExitClearance => m_ExitClearance;
        public float GropeCatchFrom => m_GropeCatchFrom;
        public float GropeCatchTo => Mathf.Max(m_GropeCatchFrom, m_GropeCatchTo);
        public float GropeReach => m_GropeReach;
        public float GropeHalfWidth => m_GropeHalfWidth;
        public float ListenCooldown => m_ListenCooldown;

        public float DoorBangSeconds => m_DoorBangSeconds;
        public float BangAfterSoundSeconds => m_BangAfterSoundSeconds;
        public float DoorBangFade => m_DoorBangFade;
        public float DoorLeafDistance => m_DoorLeafDistance;
        public float DoorClearance => m_DoorClearance;
        public float DoorwayHalfDepth => m_DoorwayHalfDepth;
        public float DoorwayHalfWidth => m_DoorwayHalfWidth;
        public Vector3 CorpseCenter => m_CorpseCenter;
        public Vector3 CorpseSize => m_CorpseSize;
        public float CorpseBackStep => m_CorpseBackStep;
        public int CorpseBackSteps => m_CorpseBackSteps;
    }
}
