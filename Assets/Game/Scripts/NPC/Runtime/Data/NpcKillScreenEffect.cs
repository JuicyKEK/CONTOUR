using System;
using UnityEngine;

namespace Game.Scripts.NPC.Runtime.Data
{
    /// <summary>
    /// Экран игрока по ходу анимации убийства (HoleFace, 'Kill_EyeStab' - удар в глаз): в момент удара в свой глаз в
    /// месте удара появляется красный круг с мягким краем и линиями-щупальцами, потом круг с линиями чернеет и
    /// проступает чёрное своей формы (картинка-маска) с мягким краем. Время - секунды от начала анимации.
    /// Потом, как у всех убийств, весь экран темнеет (FadeAt этой анимации в списке убийств профиля).
    /// Вид удара (Look): прежний круг со щупальцами или кровь в глазу (NpcEyeHitBlood, набор A или Б) - тогда поля круга и
    /// щупалец (Red, RedSeconds, CircleRadius, CircleSoftness, Tentacles) не используются.
    /// </summary>
    [Serializable]
    public struct NpcKillScreenEffect
    {
        [Tooltip("Анимация убийства, по ходу которой меняется экран (например 'Kill_EyeStab'). Пусто - экран не меняется.")]
        [NpcClipPreview] public AnimationClip Clip;

        [Tooltip("Удар в левый глаз: через сколько секунд от начала анимации появляется красный круг у левого глаза. " +
                 "Меньше нуля - у левого глаза ничего не меняется.")]
        public float LeftHitTime;

        [Tooltip("Удар в правый глаз: через сколько секунд от начала анимации появляется красный круг у правого глаза. " +
                 "Меньше нуля - у правого глаза ничего не меняется.")]
        public float RightHitTime;

        [Tooltip("За сколько секунд после удара круг с линиями становится красным.")]
        [Min(0f)] public float RedSeconds;

        [Tooltip("Когда чернеет: X - через сколько секунд после удара круг с линиями начинает чернеть и проступает " +
                 "чёрное, Y - через сколько всё уже чёрное.")]
        public Vector2 BlackFromTo;

        [Tooltip("Цвет красного круга и линий (прозрачность - насколько сквозь них видно).")]
        public Color Red;

        [Tooltip("Место удара в левый глаз на экране, доли экрана: X слева направо, Y снизу вверх (0,5; 0,5 - центр). " +
                 "Там центр красного круга.")]
        public Vector2 LeftHitPoint;

        [Tooltip("Место удара в правый глаз на экране, доли экрана: X слева направо, Y снизу вверх.")]
        public Vector2 RightHitPoint;

        [Tooltip("Для какого соотношения сторон экрана посчитаны места удара (ширина / высота; 16:9 - 1,778). На экране " +
                 "другой ширины место сдвигается по X, чтобы осталось на той же точке картинки камеры (угол обзора камеры " +
                 "задан по вертикали). 0 - не сдвигать.")]
        [Min(0f)] public float HitPointsAspect;

        [Tooltip("Радиус красного круга в высотах экрана.")]
        [Min(0f)] public float CircleRadius;

        [Tooltip("Какая часть радиуса у края круга плавно уходит в прозрачность: 0 - резкий край, 1 - прозрачнеет от " +
                 "самого центра.")]
        [Range(0f, 1f)] public float CircleSoftness;

        [Tooltip("Линии-щупальца от края красного круга.")]
        public NpcKillScreenTentacles Tentacles;

        [Tooltip("Форма чёрного у левого глаза: картинка во весь экран, непрозрачное в ней - чёрное (в импорте нужен " +
                 "Read/Write). Пусто - чернеет левая половина экрана целиком.")]
        public Texture2D BlackMask;

        [Tooltip("Форма чёрного у правого глаза. Пусто - форма левого, отражённая слева направо (чёрное справа); если и " +
                 "её нет - чернеет правая половина экрана целиком.")]
        public Texture2D RightBlackMask;

        [Tooltip("Ширина мягкого края чёрного в долях ширины экрана: на этой полосе чёрное плавно переходит в прозрачное.")]
        [Range(0f, 0.3f)] public float BlackSoftness;

        [Tooltip("Как выглядит удар в глаз: прежний красный круг со щупальцами или кровь в глазу - вспышка боли, кровь " +
                 "заливает зону глаза (сцена видна сквозь неё) и чернеет до формы чёрного. A и Б - два набора настроек крови.")]
        public NpcEyeHitLook Look;

        [Tooltip("Удар в правый глаз (кровь в глазу): «Всё, что осталось» - его кровь во весь экран, слоем ниже чёрного левого " +
                 "глаза: вспышка, всё, что ещё видно, краснеет от места удара, с сосудами, потом пятнами чернеет до совсем чёрного " +
                 "экрана. «Своя зона» - прежняя форма (правое чёрное или левое, отражённое).")]
        public NpcEyeHitRightZone RightHitCovers;
        [Tooltip("Шейдер крови в глазу: Game/UI/EyeHitBlood. Пусто - прежний круг, какой бы вид ни был выбран.")]
        public Shader BloodShader;

        [Tooltip("Кровь, набор A - «кровь заливает»: главное плёнка и подтёки.")]
        public NpcEyeHitBlood BloodA;

        [Tooltip("Кровь, набор Б - «лопнувшие сосуды»: меньше подтёков, больше сосудов, мути и покраснения.")]
        public NpcEyeHitBlood BloodB;

        public bool IsSet => Clip != null;
        public bool UsesBlood => Look != NpcEyeHitLook.Circle && BloodShader != null;
        public bool RightCoversRest => UsesBlood && RightHitCovers == NpcEyeHitRightZone.RestOfScreen;
        public NpcEyeHitBlood Blood => Look == NpcEyeHitLook.BloodA ? BloodA : BloodB;
        public string AnimatorState => NpcClipInfo.StateName(Clip);
    }
}
