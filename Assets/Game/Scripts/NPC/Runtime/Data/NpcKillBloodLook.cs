using System;
using UnityEngine;

namespace Game.Scripts.NPC.Runtime.Data
{
    /// <summary>Что рана выпускает сейчас: струю, толчок сердца, нить (кусок) или капли.</summary>
    public enum NpcKillBloodPhase
    {
        None = 0,
        Spurt = 1,
        Beat = 2,
        Thread = 3,
        Drip = 4,
    }

    /// <summary>
    /// Как выглядит кровь из ран в анимации убийства (NpcKillBloodSpurt). Культя: струя веером с разными скоростями (на конце
    /// рвётся на капли), толчки сердца, капли. Кусок: короткий всплеск, нить и капли прямо вниз. Нити тонкие (1-3 мм), разной
    /// длины и толщины; вокруг них в несколько раз больше мелких капель (1-4 мм) и редкие сгустки. Цвет тёмно-красный, почти
    /// чёрный в тени; мокрый блик - у материала (нормаль капли и блеск). Упав на пол, часть капель оставляет брызги, у культи
    /// рядом - несколько крупных. Скорости и частота - при силе раны 1.
    /// </summary>
    [Serializable]
    public struct NpcKillBloodLook
    {
        [Header("Струя культи")]
        [Tooltip("Сколько длится первая сильная струя (с).")]
        [Min(0.01f)] public float SpurtSeconds;

        [Tooltip("Нитей в секунду в струе (мелких капель вокруг - ещё Speck Share на каждую).")]
        [Min(0f)] public float SpurtRate;

        [Tooltip("Скорость струи (м/с) - самая быстрая нить.")]
        [Min(0f)] public float SpurtSpeed;

        [Tooltip("Скорости нитей: от и до (доля Spurt Speed). Разные скорости разводят струю, на конце она рвётся на капли.")]
        public Vector2 SpeedRange;

        [Tooltip("Ширина веера струи: градусы от оси раны в одну сторону.")]
        [Range(0f, 60f)] public float FanAngle;

        [Tooltip("Толщина веера: градусы поперёк него.")]
        [Range(0f, 30f)] public float FanThickness;

        [Header("Толчки сердца")]
        [Tooltip("Сколько слабеющих толчков после струи.")]
        [Range(0, 6)] public int Beats;

        [Tooltip("Раз в столько секунд толчок.")]
        [Min(0.1f)] public float BeatPeriod;

        [Tooltip("Сколько длится толчок (с).")]
        [Min(0.01f)] public float BeatSeconds;

        [Tooltip("Во сколько раз каждый толчок слабее прежнего (первый - слабее струи во столько же раз).")]
        [Range(0.1f, 1f)] public float BeatFade;

        [Tooltip("Нитей в секунду в первом толчке - доля Spurt Rate (дальше каждый слабее в Beat Fade раз).")]
        [Range(0f, 2f)] public float BeatShare;

        [Tooltip("Капель в секунду между толчками и после них.")]
        [Min(0f)] public float DripRate;

        [Tooltip("Скорость этих капель из раны (м/с).")]
        [Min(0f)] public float DripSpeed;

        [Header("Оторванный кусок")]
        [Tooltip("Всплеск куска - такая доля струи культи (и по силе, и по длительности).")]
        [Range(0f, 1f)] public float PieceGush;

        [Tooltip("Сколько после всплеска течёт нить прямо вниз (с).")]
        [Min(0f)] public float ThreadSeconds;

        [Tooltip("Частиц нити в секунду (чем больше, тем сплошнее нить).")]
        [Min(0f)] public float ThreadRate;

        [Tooltip("Капель в секунду после нити (падают прямо вниз).")]
        [Min(0f)] public float PieceDripRate;

        [Header("Нити")]
        [Tooltip("Толщина нити (м): от и до.")]
        public Vector2 StrandWidth;

        [Tooltip("Насколько нить вытягивается по скорости: быстрая - длинная, медленная - короткая.")]
        [Min(0f)] public float Stretch;

        [Tooltip("Длина нити без скорости - во столько раз больше толщины.")]
        [Min(1f)] public float MinLength;

        [Tooltip("Сколько нить струи летит целой (с): от и до; потом рвётся на мелкие капли.")]
        public Vector2 StrandLifetime;

        [Tooltip("На сколько мелких капель рвётся нить: от и до.")]
        public Vector2Int BreakDrops;

        [Header("Мелкие капли и сгустки")]
        [Tooltip("Мелких капель вокруг каждой нити струи.")]
        [Min(0f)] public float SpeckShare;

        [Tooltip("Размер мелкой капли (м): от и до.")]
        public Vector2 SpeckSize;

        [Tooltip("Разброс мелких капель - во столько раз шире веера нитей.")]
        [Min(1f)] public float SpeckSpread;

        [Tooltip("Доля сгустков среди мелких капель.")]
        [Range(0f, 0.5f)] public float ClotChance;

        [Tooltip("Размер сгустка (м): от и до.")]
        public Vector2 ClotSize;

        [Tooltip("Сколько мелкая капля живёт в воздухе (с): от и до.")]
        public Vector2 SpeckLifetime;

        [Header("Цвет")]
        [Tooltip("Цвет крови: глубокий тёмно-красный. Блик - у материала капли.")]
        public Color Color;

        [Tooltip("Разброс яркости капель: от и до (доля цвета).")]
        public Vector2 Shade;

        [Tooltip("Сколько скорости раны (её движения) получают капли: 0 - нисколько, 1 - всю.")]
        [Range(0f, 1f)] public float InheritMotion;

        [Header("Брызги на полу")]
        [Tooltip("Доля нитей, что оставляют брызги, упав на пол (0 - без брызг).")]
        [Range(0f, 1f)] public float SplatShare;

        [Tooltip("Размер брызги от нити (м): от и до.")]
        public Vector2 SplatSize;

        [Tooltip("Доля мелких капель, что оставляют брызги.")]
        [Range(0f, 1f)] public float SpeckSplatShare;

        [Tooltip("Размер брызги от мелкой капли (м): от и до.")]
        public Vector2 SpeckSplatSize;

        [Tooltip("Сколько крупных брызг у культи (ложатся рядом с ней).")]
        [Range(0, 8)] public int BigSplats;

        [Tooltip("Размер крупной брызги (м): от и до.")]
        public Vector2 BigSplatSize;

        [Tooltip("Через сколько секунд после отрыва ложатся крупные брызги.")]
        [Min(0f)] public float BigSplatDelay;

        [Tooltip("Как далеко от культи (по направлению струи) ложатся крупные брызги (м).")]
        [Min(0f)] public float BigSplatReach;

        [Tooltip("Сколько брызги лежат (с).")]
        [Min(0f)] public float SplatSeconds;

        public static NpcKillBloodLook Default => new()
        {
            SpurtSeconds = 0.22f,
            SpurtRate = 510f,
            SpurtSpeed = 3.4f,
            SpeedRange = new Vector2(0.3f, 1f),
            FanAngle = 24f,
            FanThickness = 6f,
            Beats = 3,
            BeatPeriod = 0.75f,
            BeatSeconds = 0.18f,
            BeatFade = 0.72f,
            BeatShare = 0.41f,
            DripRate = 10f,
            DripSpeed = 0.25f,
            PieceGush = 0.35f,
            ThreadSeconds = 0.9f,
            ThreadRate = 90f,
            PieceDripRate = 5f,
            StrandWidth = new Vector2(0.001f, 0.003f),
            Stretch = 0.03f,
            MinLength = 3f,
            StrandLifetime = new Vector2(0.08f, 0.26f),
            BreakDrops = new Vector2Int(1, 3),
            SpeckShare = 3.5f,
            SpeckSize = new Vector2(0.001f, 0.004f),
            SpeckSpread = 1.8f,
            ClotChance = 0.04f,
            ClotSize = new Vector2(0.005f, 0.009f),
            SpeckLifetime = new Vector2(0.5f, 1.2f),
            Color = new Color(0.21f, 0.006f, 0.006f, 1f),
            Shade = new Vector2(0.34f, 1f),
            InheritMotion = 0.4f,
            SplatShare = 0.35f,
            SplatSize = new Vector2(0.02f, 0.06f),
            SpeckSplatShare = 0.2f,
            SpeckSplatSize = new Vector2(0.006f, 0.02f),
            BigSplats = 3,
            BigSplatSize = new Vector2(0.07f, 0.13f),
            BigSplatDelay = 0.2f,
            BigSplatReach = 0.25f,
            SplatSeconds = 20f,
        };

        /// <summary>
        /// Что выпускает рана вида kind через since секунд после отрыва (при силе 1): сколько частиц в секунду (нитей - в струе,
        /// толчке и нити; капель - в каплях) и с какой скоростью.
        /// </summary>
        public NpcKillBloodPhase PhaseAt(NpcKillBloodWoundKind kind, float since, out float rate, out float speed)
        {
            rate = 0f;
            speed = 0f;

            if (since < 0f)
            {
                return NpcKillBloodPhase.None;
            }

            if (kind == NpcKillBloodWoundKind.Piece)
            {
                float gush = SpurtSeconds * Mathf.Max(0.05f, PieceGush);

                if (since < gush)
                {
                    rate = SpurtRate * PieceGush;
                    speed = SpurtSpeed * (0.35f + 0.45f * PieceGush);
                    return NpcKillBloodPhase.Spurt;
                }

                if (since < gush + ThreadSeconds)
                {
                    rate = ThreadRate;
                    speed = 0.12f;
                    return NpcKillBloodPhase.Thread;
                }

                rate = PieceDripRate;
                speed = 0.05f;
                return NpcKillBloodPhase.Drip;
            }

            if (since < SpurtSeconds)
            {
                rate = SpurtRate;
                speed = SpurtSpeed;
                return NpcKillBloodPhase.Spurt;
            }

            float fade = 1f;

            for (int beat = 1; beat <= Beats; beat++)
            {
                fade *= BeatFade;
                float start = beat * BeatPeriod;

                if (since >= start && since < start + BeatSeconds)
                {
                    rate = SpurtRate * BeatShare * fade;
                    speed = SpurtSpeed * (0.35f + 0.5f * fade);
                    return NpcKillBloodPhase.Beat;
                }
            }

            rate = DripRate;
            speed = DripSpeed;
            return NpcKillBloodPhase.Drip;
        }
    }
}
