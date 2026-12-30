using UnityEngine;

namespace Game.Scripts.Lab.Runtime.Data
{
    /// <summary>
    /// Числа лебёдки с зажимом (WinchController, WinchView): круг, полёт зажима, цепь, шум для монстров, вид и звуки. Одни на
    /// все лебёдки зала; сколько секунд заводить - в InteractionHold на рукояти (Hold Duration).
    /// Ход боя (что лебёдки берут и в каком порядке) этими числами не задаётся: он придуман для черновика и ждёт слова владельца.
    /// </summary>
    [CreateAssetMenu(menuName = "Lab/Winch Settings", fileName = "WinchSettings")]
    public class WinchSettingsSO : ScriptableObject
    {
        [Header("Круг и зажим")]
        [Tooltip("Радиус круга перед лебёдкой, м (по полу, от центра объекта Circle до корня монстра). Монстр в круге, когда дёрнули " +
                 "рычаг, - зажим летит в его оковы, вне круга - промах.")]
        [SerializeField, Min(0.1f)] private float m_CircleRadius = 1.2f;
        [Tooltip("Скорость полёта зажима, м/с: до цели (или до центра круга при промахе) он летит расстояние / скорость секунд, но " +
                 "не быстрее Clamp Flight Seconds (27 м до центра зала - около секунды).")]
        [SerializeField, Min(1f)] private float m_ClampSpeed = 25f;
        [Tooltip("Меньше стольких секунд зажим не летит (близкая цель).")]
        [SerializeField, Min(0.05f)] private float m_ClampFlightSeconds = 0.3f;
        [Tooltip("Промах: зажим падает на пол в центре круга и столько секунд лежит, прежде чем цепь начнёт сматываться.")]
        [SerializeField, Min(0f)] private float m_MissLieSeconds = 0.4f;
        [Tooltip("За сколько секунд цепь сматывается после промаха или когда монстр вырвался. Потом лебёдку можно заводить снова.")]
        [SerializeField, Min(0.1f)] private float m_ReelSeconds = 2.5f;
        [Tooltip("Сколько цепи лебёдка отпускает пойманной руке, м (от выхода цепи): монстр на одной цепи ходит не дальше. Около 24 м - " +
                 "от выхода цепи одной лебёдки руки до дальнего края круга другой.")]
        [SerializeField, Min(1f)] private float m_LeashLength = 24f;
        [Tooltip("Запас цепи, м, если цель дальше Leash Length (лебёдка шеи в 27 м): длина цепи - расстояние в миг захвата плюс столько.")]
        [SerializeField, Min(0f)] private float m_ChainSlack = 0.3f;
        [Tooltip("Рисуется цепь длиной «расстояние до зажима + столько», не длиннее отпущенной: провис лебёдка подбирает сама.")]
        [SerializeField, Min(0f)] private float m_HoldSlackDraw = 1f;

        [Header("Тугая цепь")]
        [Tooltip("Провис тугой цепи (цель скована и растянута), м на метр пролёта: 0,01 - 13 см на 13 м.")]
        [SerializeField, Min(0f)] private float m_TautSagPerMeter = 0.01f;
        [Tooltip("За столько секунд лебёдка выбирает слабину: цепь поднимается с пола и становится прямой (в клипах захвата " +
                 "рывок на кадрах 14-15, 0,47-0,5 с).")]
        [SerializeField, Min(0.05f)] private float m_TakeUpSeconds = 0.5f;
        [Tooltip("За столько секунд тугая цепь снова провисает, когда натяжение ушло (на привязи одной рукой).")]
        [SerializeField, Min(0.05f)] private float m_PayOutSeconds = 0.8f;
        [Tooltip("Лебёдка начала выбирать слабину - этот звук (цепь ползёт и поднимается с пола, храповик). Пусто - без звука.")]
        [SerializeField] private AudioClip m_TakeUpSound;
        [Tooltip("Цепь стала прямой (через Take Up Seconds) - этот звук. Пусто - без звука.")]
        [SerializeField] private AudioClip m_TautSound;
        [Tooltip("Громкость звука натяжения.")]
        [SerializeField, Range(0f, 1f)] private float m_TautVolume = 1f;
        [Tooltip("Дрожь тугой цепи на рывках: на сколько метров середина цепи отходит от прямой на каждый м/с² рывка точки на теле.")]
        [SerializeField, Min(0f)] private float m_TrembleGain = 0.004f;
        [Tooltip("Дрожь тугой цепи - не больше стольких метров.")]
        [SerializeField, Min(0f)] private float m_TrembleMax = 0.08f;
        [Tooltip("Дрожь затухает за столько секунд.")]
        [SerializeField, Min(0.01f)] private float m_TrembleDecay = 0.3f;
        [Tooltip("Частота дрожи, колебаний в секунду.")]
        [SerializeField, Min(0.1f)] private float m_TrembleFrequency = 9f;

        [Header("Шум для монстров, м по полу (0 - не слышно)")]
        [Tooltip("Пока рукоять крутят.")]
        [SerializeField, Min(0f)] private float m_WindNoiseRadius = 30f;
        [Tooltip("Выстрел зажима (рычаг).")]
        [SerializeField, Min(0f)] private float m_FireNoiseRadius = 20f;
        [Tooltip("Сколько секунд слышно выстрел зажима.")]
        [SerializeField, Min(0f)] private float m_FireNoiseSeconds = 1f;
        [Tooltip("Пока цепь сматывается.")]
        [SerializeField, Min(0f)] private float m_ReelNoiseRadius = 30f;

        [Header("Вид")]
        [Tooltip("На сколько градусов поворачивается барабан за весь завод (сматывание - обратно).")]
        [SerializeField] private float m_DrumDegrees = 360f;
        [Tooltip("На сколько градусов поворачивается рукоять за весь завод.")]
        [SerializeField] private float m_CrankDegrees = 1570f;
        [Tooltip("Сколько оборотов шестерни (Pinion) на один оборот барабана.")]
        [SerializeField] private float m_PinionPerDrum = 4.36f;
        [Tooltip("Радиус барабана по цепи, м: барабан доворачивается, когда цепь уходит наружу.")]
        [SerializeField, Min(0.01f)] private float m_DrumRadius = 0.3f;
        [Tooltip("Радиус верхнего блока (Sheave), м: блок крутится, когда цепь бежит через него.")]
        [SerializeField, Min(0.01f)] private float m_SheaveRadius = 0.2f;
        [Tooltip("Цепь внутри лебёдки (Chain_Feed) «бежит» сдвигом по кругу на столько метров (два шага звена).")]
        [SerializeField, Min(0.01f)] private float m_FeedLoop = 0.2f;
        [Tooltip("На сколько градусов откидывается рычаг, когда его дёрнули (вокруг его оси; минус - к игроку).")]
        [SerializeField] private float m_LeverPulledAngle = -40f;
        [Tooltip("За сколько секунд рычаг откидывается и за сколько возвращается.")]
        [SerializeField, Min(0.01f)] private float m_LeverMoveSeconds = 0.15f;
        [Tooltip("Стопор: на сколько градусов поворачивается, когда его сняли с пульта (единственный знак для игрока).")]
        [SerializeField] private float m_StopperOpenAngle = 70f;
        [Tooltip("За сколько секунд стопор поворачивается.")]
        [SerializeField, Min(0.01f)] private float m_StopperMoveSeconds = 0.5f;
        [Tooltip("Створки зажима в полёте открыты на столько градусов.")]
        [SerializeField] private float m_JawOpenAngle = 50f;
        [Tooltip("Створки зажима на шее (шея толще запястья) - на столько градусов.")]
        [SerializeField] private float m_JawNeckAngle = 18f;
        [Tooltip("За сколько секунд створки зажима открываются или смыкаются.")]
        [SerializeField, Min(0.01f)] private float m_JawMoveSeconds = 0.08f;
        [Tooltip("Манжета на запястье (WinchView, «Поворот от цели»): за сколько секунд после захвата зажим плавно доворачивается с линии " +
                 "цепи на предплечье.")]
        [SerializeField, Min(0f)] private float m_GripTurnSeconds = 0.15f;

        [Header("Цепь")]
        [Tooltip("Звено цепи (модель). Пусто - цепь не рисуется.")]
        [SerializeField] private GameObject m_LinkPrefab;
        [Tooltip("Масштаб звена (Lab_Chain_1m.fbx: 1).")]
        [SerializeField, Min(0.001f)] private float m_LinkScale = 1f;
        [Tooltip("Шаг звеньев по цепи, м (длина одного куска модели: Lab_Chain_1m.fbx - 1 м).")]
        [SerializeField, Min(0.01f)] private float m_LinkStep = 1f;
        [Tooltip("Звено - кусок цепи с пивотом в начале, вдоль +Z (Lab_Chain_1m.fbx): куски кладутся по провису один за другим и " +
                 "чуть растягиваются или сжимаются по длине, чтобы цепь вышла ровно от лебёдки до зажима. Выключено - одиночные звенья " +
                 "с пивотом в середине (через одно повёрнуты на 90 градусов).")]
        [SerializeField] private bool m_LinkIsPiece = true;
        [Tooltip("Насколько провисает цепь, когда не натянута: доля её длины.")]
        [SerializeField, Range(0f, 0.5f)] private float m_Sag = 0.12f;
        [Tooltip("Больше стольких звеньев цепь не рисуется (длинная цепь - звенья реже).")]
        [SerializeField, Min(2)] private int m_MaxLinks = 120;

        [Header("Круг на полу")]
        [Tooltip("Материал линии круга. Пусто - круг не рисуется.")]
        [SerializeField] private Material m_CircleMaterial;
        [Tooltip("Толщина линии круга, м.")]
        [SerializeField, Min(0.005f)] private float m_CircleLineWidth = 0.06f;

        [Header("Звуки")]
        [Tooltip("Завод (пока крутят рукоять), зациклен.")]
        [SerializeField] private AudioClip m_WindLoop;
        [Tooltip("Сматывание цепи, зациклено. Пусто - звук завода.")]
        [SerializeField] private AudioClip m_ReelLoop;
        [Tooltip("Высота звука сматывания (1 - как есть).")]
        [SerializeField, Range(0.5f, 2f)] private float m_ReelPitch = 1.25f;
        [Tooltip("Рычаг: зажим выстрелил.")]
        [SerializeField] private AudioClip m_FireSound;
        [Tooltip("Зажим защёлкнулся на оковах.")]
        [SerializeField] private AudioClip m_CatchSound;
        [Tooltip("Щелчок зажима - через столько секунд после захвата (в клипах захвата щелчок на кадре 6 = 0,2 с).")]
        [SerializeField, Min(0f)] private float m_CatchSoundDelay = 0.2f;
        [Tooltip("Монстр на цепи ходит, и лебёдка отпускает или подбирает цепь быстрее стольких м/с - слышно сматывание.")]
        [SerializeField, Min(0.01f)] private float m_PayOutSoundSpeed = 0.3f;
        [Tooltip("Промах: зажим упал на пол.")]
        [SerializeField] private AudioClip m_MissSound;
        [Tooltip("Громкость звуков лебёдки.")]
        [SerializeField, Range(0f, 1f)] private float m_Volume = 0.9f;

        public float CircleRadius => m_CircleRadius;
        public float ClampSpeed => m_ClampSpeed;
        public float ClampFlightSeconds => m_ClampFlightSeconds;
        public float LeashLength => m_LeashLength;
        public float HoldSlackDraw => m_HoldSlackDraw;
        public float TautSagPerMeter => m_TautSagPerMeter;
        public float TakeUpSeconds => m_TakeUpSeconds;
        public float PayOutSeconds => m_PayOutSeconds;
        public AudioClip TakeUpSound => m_TakeUpSound;
        public AudioClip TautSound => m_TautSound;
        public float TautVolume => m_TautVolume;
        public float TrembleGain => m_TrembleGain;
        public float TrembleMax => m_TrembleMax;
        public float TrembleDecay => m_TrembleDecay;
        public float TrembleFrequency => m_TrembleFrequency;
        public float CatchSoundDelay => m_CatchSoundDelay;
        public float PayOutSoundSpeed => m_PayOutSoundSpeed;
        public float MissLieSeconds => m_MissLieSeconds;
        public float ReelSeconds => m_ReelSeconds;
        public float ChainSlack => m_ChainSlack;
        public float WindNoiseRadius => m_WindNoiseRadius;
        public float FireNoiseRadius => m_FireNoiseRadius;
        public float FireNoiseSeconds => m_FireNoiseSeconds;
        public float ReelNoiseRadius => m_ReelNoiseRadius;
        public float DrumDegrees => m_DrumDegrees;
        public float CrankDegrees => m_CrankDegrees;
        public float PinionPerDrum => m_PinionPerDrum;
        public float DrumRadius => m_DrumRadius;
        public float SheaveRadius => m_SheaveRadius;
        public float FeedLoop => m_FeedLoop;
        public float LeverPulledAngle => m_LeverPulledAngle;
        public float LeverMoveSeconds => m_LeverMoveSeconds;
        public float StopperOpenAngle => m_StopperOpenAngle;
        public float StopperMoveSeconds => m_StopperMoveSeconds;
        public float JawOpenAngle => m_JawOpenAngle;
        public float JawNeckAngle => m_JawNeckAngle;
        public float JawMoveSeconds => m_JawMoveSeconds;
        public float GripTurnSeconds => m_GripTurnSeconds;
        public GameObject LinkPrefab => m_LinkPrefab;
        public float LinkScale => m_LinkScale;
        public float LinkStep => m_LinkStep;
        public bool LinkIsPiece => m_LinkIsPiece;
        public float Sag => m_Sag;
        public int MaxLinks => m_MaxLinks;
        public Material CircleMaterial => m_CircleMaterial;
        public float CircleLineWidth => m_CircleLineWidth;
        public AudioClip WindLoop => m_WindLoop;
        public AudioClip ReelLoop => m_ReelLoop != null ? m_ReelLoop : m_WindLoop;
        public float ReelPitch => m_ReelPitch;
        public AudioClip FireSound => m_FireSound;
        public AudioClip CatchSound => m_CatchSound;
        public AudioClip MissSound => m_MissSound;
        public float Volume => m_Volume;
    }
}
