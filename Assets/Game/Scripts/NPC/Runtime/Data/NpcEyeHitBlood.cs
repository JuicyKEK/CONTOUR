using System;
using UnityEngine;

namespace Game.Scripts.NPC.Runtime.Data
{
    /// <summary>
    /// Как выглядит удар в глаз на экране игрока (NpcKillScreenEffect.Look).
    /// </summary>
    public enum NpcEyeHitLook
    {
        [InspectorName("Прежний красный круг со щупальцами")]
        Circle = 0,

        [InspectorName("Кровь, набор A - заливает (плёнка и подтёки)")]
        BloodA = 1,

        [InspectorName("Кровь, набор Б - лопнувшие сосуды")]
        BloodB = 2,
    }

    /// <summary>
    /// Удар в правый глаз (кровь в глазу, NpcKillScreenEffect.RightHitCovers): что закрывает его кровь.
    /// </summary>
    public enum NpcEyeHitRightZone
    {
        [InspectorName("Всё, что осталось от экрана (ниже чёрного левого)")]
        RestOfScreen = 0,
        [InspectorName("Своя зона (правое чёрное или левое, отражённое)")]
        OwnZone = 1,
    }

    /// <summary>
    /// Удар в глаз - то, что видит сам пострадавший глаз (EyeHitBloodLayer, шейдер Game/UI/EyeHitBlood): короткая вспышка
    /// боли, потом кровь от места удара и из-под века заливает зону этого глаза (ту, что потом станет чёрной) - плёнка
    /// умножает картинку, сцена видна сквозь неё; сгустки, подтёки вниз, сосуды по краю, красная муть, еле заметный пульс.
    /// С BlackFromTo кровь густеет через тёмный буро-красный до чёрного, к концу остаётся ровно форма чёрного.
    /// Размеры - в высотах экрана, время - секунды от удара.
    /// </summary>
    [Serializable]
    public struct NpcEyeHitBlood
    {
        [Header("Вспышка")]
        [Tooltip("Сила вспышки боли в момент удара: тёплый белый свет, ярче всего в месте удара, только в зоне этого глаза. " +
                 "0 - без вспышки.")]
        [Min(0f)] public float Flash;

        [Tooltip("За сколько секунд вспышка гаснет совсем.")]
        [Min(0.01f)] public float FlashSeconds;

        [Tooltip("Цвет вспышки.")]
        public Color FlashColor;

        [Tooltip("Сила неровных лучей вспышки от места удара (0 - только свечение).")]
        [Min(0f)] public float FlashRays;

        [Header("Кровь")]
        [Tooltip("Цвет тонкого слоя крови: сквозь него картинка темнеет до этого цвета (каждый канал - во столько раз). " +
                 "Чем темнее канал, тем сильнее кровь его гасит; красный должен быть светлым.")]
        public Color BloodColor;

        [Tooltip("Цвет, через который кровь чернеет (тёмный буро-красный).")]
        public Color DarkColor;

        [Tooltip("Общая густота крови: больше - темнее и краснее везде.")]
        [Min(0f)] public float Density;

        [Tooltip("За сколько секунд после удара кровь заливает зону глаза.")]
        [Min(0.01f)] public float FloodSeconds;

        [Tooltip("Насколько кровь идёт сверху, из-под века (0 - только от места удара).")]
        [Min(0f)] public float FromLid;

        [Tooltip("Густота тонкой плёнки в середине зоны.")]
        [Min(0f)] public float Thin;

        [Tooltip("Насколько гуще у места удара.")]
        [Min(0f)] public float AtHit;

        [Tooltip("Насколько гуще по краю зоны.")]
        [Min(0f)] public float AtZoneEdge;

        [Tooltip("Сгустки: насколько гуще пятнами.")]
        [Min(0f)] public float Clots;

        [Tooltip("Насколько гуще у века (верх экрана).")]
        [Min(0f)] public float AtLid;

        [Tooltip("Насколько гуще у внешнего края экрана (у левого глаза - слева, у правого - справа).")]
        [Min(0f)] public float AtOuterEdge;

        [Tooltip("Несколько тонких вертикальных полос, где кровь жиже и прозрачнее: насколько жиже (0 - полос нет).")]
        [Range(0f, 1f)] public float ClearStreaks;

        [Header("Подтёки и сосуды")]
        [Tooltip("Сколько подтёков ползёт вниз из-под века: длинные, тонкие, снизу толще, с каплей на конце.")]
        [Range(0, 6)] public int Drips;

        [Tooltip("Густота подтёков.")]
        [Min(0f)] public float DripThickness;

        [Tooltip("Насколько тонкие ветвящиеся сосуды темнят картинку (0 - не темнят).")]
        [Min(0f)] public float Vessels;

        [Tooltip("Сколько сосудов (ветвящихся деревьев): от края зоны внутрь, четверть - от места удара наружу.")]
        [Range(0, 80)] public int VesselCount;

        [Tooltip("Сосуды видны и на красной мути: светлые красные ветки поверх неё (цвет - муть, вдвое ярче). " +
                 "0 - сосуды только темнят картинку.")]
        [Min(0f)] public float VeinGlow;

        [Tooltip("Как далеко сосуды тянутся внутрь зоны, в долях высоты экрана (ветки - короче, толщина разная).")]
        [Range(0.05f, 1f)] public float VeinReach;

        [Header("Муть и пульс")]
        [Tooltip("Красная муть над залитой зоной: прибавляется к картинке, видна и в тёмных местах (вместо размытия).")]
        [Min(0f)] public float Murk;

        [Tooltip("Цвет мути.")]
        public Color MurkColor;

        [Tooltip("Пульс: насколько густота дышит ударами сердца (0 - не дышит).")]
        [Range(0f, 0.5f)] public float Pulse;

        [Tooltip("Ударов сердца в секунду.")]
        [Min(0f)] public float PulsePerSecond;

        [Tooltip("Число для узора крови у левого глаза; у правого - это число + 12. Другое число - другой узор " +
                 "(при каждом убийстве один и тот же).")]
        public int Seed;

        /// <summary>Набор A - «кровь заливает»: главное плёнка и подтёки (лист eyehit_A_sheet 24.12).</summary>
        public static NpcEyeHitBlood PresetA => new NpcEyeHitBlood
        {
            Flash = 1.1f, FlashSeconds = 0.1f, FlashColor = new Color(1f, 0.93f, 0.8f), FlashRays = 0.35f,
            BloodColor = new Color(0.741f, 0.055f, 0.037f), DarkColor = new Color(0.407f, 0.287f, 0.15f),
            Density = 1f, FloodSeconds = 0.25f, FromLid = 0.55f,
            Thin = 0.45f, AtHit = 1.8f, AtZoneEdge = 1.3f, Clots = 1.6f, AtLid = 1.4f, AtOuterEdge = 1.1f, ClearStreaks = 0.65f,
            Drips = 4, DripThickness = 2.6f, Vessels = 0.45f, VesselCount = 40, VeinGlow = 0.7f, VeinReach = 0.6f,
            Murk = 0.45f, MurkColor = new Color(0.42f, 0.045f, 0.03f), Pulse = 0.05f, PulsePerSecond = 2f, Seed = 11,
        };

        /// <summary>Набор Б - «лопнувшие сосуды»: меньше подтёков, больше сосудов, мути и покраснения (лист eyehit_B_sheet 24.12).</summary>
        public static NpcEyeHitBlood PresetB => new NpcEyeHitBlood
        {
            Flash = 1.1f, FlashSeconds = 0.1f, FlashColor = new Color(1f, 0.93f, 0.8f), FlashRays = 0.35f,
            BloodColor = new Color(0.741f, 0.055f, 0.037f), DarkColor = new Color(0.407f, 0.287f, 0.15f),
            Density = 0.8f, FloodSeconds = 0.35f, FromLid = 0.35f,
            Thin = 0.65f, AtHit = 1.2f, AtZoneEdge = 0.9f, Clots = 0.7f, AtLid = 1.4f, AtOuterEdge = 1.1f, ClearStreaks = 0.65f,
            Drips = 1, DripThickness = 2f, Vessels = 1.3f, VesselCount = 40, VeinGlow = 0.7f, VeinReach = 0.6f,
            Murk = 0.75f, MurkColor = new Color(0.42f, 0.045f, 0.03f), Pulse = 0.06f, PulsePerSecond = 2f, Seed = 11,
        };
    }
}
