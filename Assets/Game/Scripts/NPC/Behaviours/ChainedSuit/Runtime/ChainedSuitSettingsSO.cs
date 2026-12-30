using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.ChainedSuit
{
    /// <summary>
    /// Числа ChainedSuit (ChainedSuitBehaviour). Зрение, скорости (Search Speed - на шум, Chase Speed - погоня), Catch Distance и
    /// через сколько секунд он бросает погоню - в типе бота (NpcTypeDefinitionSO); здесь - то, чего у типа нет.
    /// Твёрдо от владельца только конец: на коленях, цепи на шее и руках, руки растянуты. Слух, привязь, удар цепью и время до
    /// освобождения руки придуманы для черновика и ждут его слова.
    /// </summary>
    [CreateAssetMenu(menuName = "NPC/ChainedSuit Settings", fileName = "ChainedSuitSettings")]
    public class ChainedSuitSettingsSO : ScriptableObject
    {
        [Header("Слух")]
        [Tooltip("На сколько метров по полу он слышит обычный шаг игрока (когда его цепи молчат).")]
        [SerializeField, Min(0f)] private float m_WalkHearDistance = 7f;
        [Tooltip("...бег.")]
        [SerializeField, Min(0f)] private float m_SprintHearDistance = 16f;
        [Tooltip("...шаг вприсядку (0 - не слышит).")]
        [SerializeField, Min(0f)] private float m_CrouchHearDistance;
        [Tooltip("...приземление после прыжка или падения.")]
        [SerializeField, Min(0f)] private float m_LandingHearDistance = 10f;
        [Tooltip("Шаг выше или ниже его ног больше чем на столько метров - с другого этажа, не слышит (средний этаж - на 4 м выше " +
                 "зала).")]
        [SerializeField, Min(0.5f)] private float m_FloorHeight = 2.5f;
        [Tooltip("Цепи звенят, пока он идёт быстрее стольких м/с, мечется или бьёт цепью: тогда шагов игрока он не слышит (шум " +
                 "лебёдок слышит всегда).")]
        [SerializeField, Min(0f)] private float m_ClinkSpeed = 0.3f;
        [Tooltip("Через сколько секунд после того, как он встал, цепи стихают и он снова слышит шаги.")]
        [SerializeField, Min(0f)] private float m_ChainQuietSeconds = 0.8f;
        [Tooltip("Пришёл на шум лебёдки (в центр её круга) - стоит и слушает столько секунд: окно, чтобы дёрнуть рычаг. В это время " +
                 "шагов и шума не слушает и за игроком не идёт, но убьёт, если тот подошёл вплотную.")]
        [SerializeField, Min(0f)] private float m_NoiseListenSeconds = 4f;
        [Tooltip("Услышал механизм (лебёдку) и пошёл к нему - этот звук с его тела: игрок слышит, что монстр услышал. Пусто - без звука.")]
        [SerializeField] private AudioClip m_HeardMachineSound;
        [Tooltip("Громкость звука «услышал механизм».")]
        [SerializeField, Range(0f, 1f)] private float m_HeardMachineVolume = 1f;
        [Tooltip("Звук «услышал механизм» слышно на столько метров - не меньше, чем он слышит лебёдку (Wind/Reel Noise Radius, 30 м), " +
                 "чтобы игрок у лебёдки его услышал. Остальные его звуки - по профилю звуков.")]
        [SerializeField, Min(1f)] private float m_HeardMachineDistance = 32f;
        [Tooltip("Звук «услышал механизм» - не чаще раза в столько секунд (пока лебёдку заводят, он слышит её каждый кадр).")]
        [SerializeField, Min(0f)] private float m_HeardMachineCooldown = 8f;

        [Header("Убийство")]
        [Tooltip("Погоня переходит в убийство, когда до игрока не дальше Catch Distance типа бота плюс столько метров.")]
        [SerializeField, Min(0f)] private float m_KillReachMargin = 0.3f;
        [Tooltip("Убивает, только если ноги игрока выше или ниже его ног не больше чем на столько метров: у подножия лестницы, на " +
                 "площадке, вплотную на ступенях. Выше - идёт за игроком по лестнице.")]
        [SerializeField, Min(0f)] private float m_KillMaxHeight = 0.5f;

        [Header("На привязи за одну руку")]
        [Tooltip("Ключ удара цепью свободной рукой (состояние аниматора / звук профиля).")]
        [SerializeField] private string m_SwingKey = "ChainSwing";
        [Tooltip("Удар цепью достаёт игрока не дальше стольких метров от его корня (по полу).")]
        [SerializeField, Min(0f)] private float m_SwingReach = 3f;
        [Tooltip("На какой секунде удара цепь достаёт игрока: игрок ещё в досягаемости - убийство.")]
        [SerializeField, Min(0f)] private float m_SwingHitTime = 1.2f;
        [Tooltip("Сколько секунд длится удар (дальше - снова погоня).")]
        [SerializeField, Min(0.1f)] private float m_SwingDuration = 2.4f;
        [Tooltip("Сколько секунд после промаха он не бьёт снова.")]
        [SerializeField, Min(0f)] private float m_SwingCooldown = 1.5f;
        [Tooltip("Бьёт цепью, когда до края привязи осталось меньше стольких метров, а игрок дальше, чем он дойдёт.")]
        [SerializeField, Min(0f)] private float m_LeashEdgeMargin = 0.3f;

        [Header("Оковы")]
        [Tooltip("Сколько секунд он дёргается, когда зажим взял первую руку (клипы Snare_L / Snare_R, 78 кадров), прежде чем снова " +
                 "двигаться.")]
        [SerializeField, Min(0f)] private float m_SnareSeconds = 2.6f;
        [Tooltip("Сколько секунд он дёргается, когда зажим взял вторую руку (Snare_R_Second / Snare_L_Second, 72 кадра); потом его " +
                 "тянут к точке удержания.")]
        [SerializeField, Min(0f)] private float m_SecondSnareSeconds = 2.4f;
        [Tooltip("Сколько секунд играет Snare_Neck_Kneel (зажим взял шею, он падает на колени, 108 кадров), потом Kneel_Idle навсегда.")]
        [SerializeField, Min(0f)] private float m_NeckSnareSeconds = 3.6f;
        [Tooltip("Захват руки: столько секунд от щелчка цепь тугая (лебёдка выбирает слабину, на кадрах 14-15 рывок по прямой цепи), " +
                 "потом на привязи одной рукой снова провисает.")]
        [SerializeField, Min(0f)] private float m_SnareTautSeconds = 0.6f;
        [Tooltip("За первые столько секунд захвата руки он доворачивается так, чтобы лебёдка правой руки была справа от него, левой - " +
                 "слева (клипы рассчитаны на лебёдки по бокам).")]
        [SerializeField, Min(0.01f)] private float m_SnareTurnSeconds = 0.3f;
        [Tooltip("Взяты обе руки - лебёдки тянут его к точке удержания (Hold Point) с такой скоростью, м/с, лицом туда, куда смотрит " +
                 "точка (Dragged_L / Dragged_R).")]
        [SerializeField, Min(0.1f)] private float m_DragSpeed = 1.5f;
        [Tooltip("На какую скорость рассчитаны ноги в Dragged_L / Dragged_R, м/с: клип ускоряется в долю «скорость волочения / эта» " +
                 "(1,5 / 0,9 = 1,67) - на зацепе подошва стоит на полу.")]
        [SerializeField, Min(0.1f)] private float m_DragClipSpeed = 0.9f;
        [Tooltip("Параметр аниматора (float), множитель скорости состояний Dragged_L / Dragged_R.")]
        [SerializeField] private string m_DragSpeedParameter = "DragSpeed";
        [Tooltip("Переход в Dragged_L / Dragged_R и из них в Bound_Thrash, с: свои цепи модели в кадре 0 Dragged лежат иначе, чем в " +
                 "Bound_Thrash.")]
        [SerializeField, Min(0f)] private float m_DragFadeSeconds = 0.2f;
        [Tooltip("Скован за обе руки - через столько секунд рука, пойманная раньше, вырывается (её лебёдку заводят снова).")]
        [SerializeField, Min(1f)] private float m_BoundSeconds = 60f;
        [Tooltip("Рука вырывается (Break_R / Break_L, 36 кадров): столько секунд клип, потом снова ходит на привязи другой руки.")]
        [SerializeField, Min(0f)] private float m_BreakSeconds = 1.2f;
        [Tooltip("На какой секунде Break_* зажим слетает с руки (кадр 14 = 0,47 с): тогда лебёдка отпускает руку и сматывает цепь.")]
        [SerializeField, Min(0f)] private float m_BreakReleaseSeconds = 0.467f;

        [Header("Руки по линии цепи")]
        [Tooltip("Скован и растянут: предплечья доворачиваются на выход цепи лебёдки с таким весом (0 - не трогать позу клипа).")]
        [SerializeField, Range(0f, 1f)] private float m_ArmAimWeight = 1f;
        [Tooltip("Не больше стольких градусов поправки на руку.")]
        [SerializeField, Range(0f, 60f)] private float m_ArmAimMaxDegrees = 30f;
        [Tooltip("Вес поправки нарастает и спадает за столько секунд.")]
        [SerializeField, Min(0.01f)] private float m_ArmAimSeconds = 0.5f;
        [Tooltip("Кости руки: плечо, предплечье, кисть - имя без стороны; сторона - суффикс.")]
        [SerializeField] private string m_UpperArmName = "UpperArm";
        [SerializeField] private string m_ForeArmName = "ForeArm";
        [SerializeField] private string m_HandName = "Hand";
        [SerializeField] private string m_LeftSuffix = ".L";
        [SerializeField] private string m_RightSuffix = ".R";

        [Header("Клипы оков (состояния аниматора)")]
        [Tooltip("Первая рука - левая.")]
        [SerializeField] private string m_SnareLeftKey = "Snare_L";
        [Tooltip("Первая рука - правая.")]
        [SerializeField] private string m_SnareRightKey = "Snare_R";
        [Tooltip("Вторая рука - левая (правая уже на цепи).")]
        [SerializeField] private string m_SnareLeftSecondKey = "Snare_L_Second";
        [Tooltip("Вторая рука - правая (левая уже на цепи).")]
        [SerializeField] private string m_SnareRightSecondKey = "Snare_R_Second";
        [Tooltip("Стоит на привязи за левую руку.")]
        [SerializeField] private string m_LeashedIdleKey = "Leashed_Idle";
        [Tooltip("Стоит на привязи за правую руку.")]
        [SerializeField] private string m_LeashedIdleRightKey = "Leashed_Idle_R";
        [Tooltip("Его волокут к точке удержания влево (боком).")]
        [SerializeField] private string m_DraggedLeftKey = "Dragged_L";
        [Tooltip("...вправо.")]
        [SerializeField] private string m_DraggedRightKey = "Dragged_R";
        [Tooltip("Вырывает правую руку (дальше на привязи левой).")]
        [SerializeField] private string m_BreakRightKey = "Break_R";
        [Tooltip("Вырывает левую руку (дальше на привязи правой).")]
        [SerializeField] private string m_BreakLeftKey = "Break_L";
        [Tooltip("Скован за обе руки: мечется на месте.")]
        [SerializeField] private string m_BoundKey = "Bound_Thrash";
        [SerializeField] private string m_NeckSnareKey = "Snare_Neck_Kneel";
        [Tooltip("На коленях навсегда.")]
        [SerializeField] private string m_KneelKey = "Kneel_Idle";

        [Header("Точки на теле (объекты в модели)")]
        [Tooltip("Левое запястье: сюда цепляется зажим и цепь.")]
        [SerializeField] private string m_LeftPointName = "ChainPoint_L";
        [SerializeField] private string m_RightPointName = "ChainPoint_R";
        [Tooltip("Загривок.")]
        [SerializeField] private string m_NeckPointName = "ChainPoint_Neck";
        [Tooltip("Манжета на руке стоит по предплечью (от кисти к локтю), верхом - к этой точке сверху рукава (левая рука). Пусто - зажим " +
                 "по цепи.")]
        [SerializeField] private string m_GripUpLeftName = "ChainPoint_L";
        [Tooltip("То же для правой руки.")]
        [SerializeField] private string m_GripUpRightName = "ChainPoint_R";

        [Header("На коленях")]
        [Tooltip("Высота капсулы на коленях, м: стоящий не мешает проходу, а этот - не выше. Агент выключается.")]
        [SerializeField, Min(0.2f)] private float m_KneelCapsuleHeight = 1.2f;
        [Tooltip("Радиус капсулы на коленях, м.")]
        [SerializeField, Min(0.05f)] private float m_KneelCapsuleRadius = 0.4f;

        public float WalkHearDistance => m_WalkHearDistance;
        public float SprintHearDistance => m_SprintHearDistance;
        public float CrouchHearDistance => m_CrouchHearDistance;
        public float LandingHearDistance => m_LandingHearDistance;
        public float FloorHeight => m_FloorHeight;
        public float ClinkSpeed => m_ClinkSpeed;
        public float ChainQuietSeconds => m_ChainQuietSeconds;
        public float NoiseListenSeconds => m_NoiseListenSeconds;
        public AudioClip HeardMachineSound => m_HeardMachineSound;
        public float HeardMachineVolume => m_HeardMachineVolume;
        public float HeardMachineDistance => m_HeardMachineDistance;
        public float HeardMachineCooldown => m_HeardMachineCooldown;
        public float KillReachMargin => m_KillReachMargin;
        public float KillMaxHeight => m_KillMaxHeight;
        public string SwingKey => m_SwingKey;
        public float SwingReach => m_SwingReach;
        public float SwingHitTime => m_SwingHitTime;
        public float SwingDuration => m_SwingDuration;
        public float SwingCooldown => m_SwingCooldown;
        public float LeashEdgeMargin => m_LeashEdgeMargin;
        public float SnareSeconds => m_SnareSeconds;
        public float SecondSnareSeconds => m_SecondSnareSeconds;
        public float NeckSnareSeconds => m_NeckSnareSeconds;
        public float SnareTurnSeconds => m_SnareTurnSeconds;
        public float SnareTautSeconds => m_SnareTautSeconds;
        public float ArmAimWeight => m_ArmAimWeight;
        public float ArmAimMaxDegrees => m_ArmAimMaxDegrees;
        public float ArmAimSeconds => m_ArmAimSeconds;
        public string UpperArmName => m_UpperArmName;
        public string ForeArmName => m_ForeArmName;
        public string HandName => m_HandName;
        public string LeftSuffix => m_LeftSuffix;
        public string RightSuffix => m_RightSuffix;
        public float DragSpeed => m_DragSpeed;
        public float DragClipSpeed => m_DragClipSpeed;
        public float DragFadeSeconds => m_DragFadeSeconds;
        public string DragSpeedParameter => m_DragSpeedParameter;
        public float BreakSeconds => m_BreakSeconds;
        public float BreakReleaseSeconds => m_BreakReleaseSeconds;
        public string BreakRightKey => m_BreakRightKey;
        public string BreakLeftKey => m_BreakLeftKey;
        public float BoundSeconds => m_BoundSeconds;
        public string SnareLeftKey => m_SnareLeftKey;
        public string SnareRightKey => m_SnareRightKey;
        public string SnareLeftSecondKey => m_SnareLeftSecondKey;
        public string SnareRightSecondKey => m_SnareRightSecondKey;
        public string LeashedIdleKey => m_LeashedIdleKey;
        public string LeashedIdleRightKey => m_LeashedIdleRightKey;
        public string DraggedLeftKey => m_DraggedLeftKey;
        public string DraggedRightKey => m_DraggedRightKey;
        public string BoundKey => m_BoundKey;
        public string NeckSnareKey => m_NeckSnareKey;
        public string KneelKey => m_KneelKey;
        public string LeftPointName => m_LeftPointName;
        public string RightPointName => m_RightPointName;
        public string NeckPointName => m_NeckPointName;
        public string GripUpLeftName => m_GripUpLeftName;
        public string GripUpRightName => m_GripUpRightName;
        public float KneelCapsuleHeight => m_KneelCapsuleHeight;
        public float KneelCapsuleRadius => m_KneelCapsuleRadius;
    }
}
