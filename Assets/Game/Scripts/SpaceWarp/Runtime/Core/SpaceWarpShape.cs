using System;
using UnityEngine;

namespace Game.Scripts.SpaceWarp.Core
{
    /// <summary>Числа изгиба. Длины волн - в метрах вдоль коридора, скорости - насколько быстро волна течёт со временем.</summary>
    [Serializable]
    public struct SpaceWarpShape
    {
        [Header("Закрутка места")]
        [Tooltip("Сколько оборотов набирает коридор от начала зоны до конца. 0,5 - выход перевёрнут относительно входа.")]
        public float TwistTurns;
        [Tooltip("Насколько коридор качается вокруг своей оси, рад.")]
        public float TwistSway;
        [Tooltip("Длина волны качания, м.")]
        [Min(0.1f)] public float TwistLength;
        [Tooltip("Скорость волны качания, рад/с.")]
        public float TwistSpeed;

        [Header("Спираль от расстояния до камеры")]
        [Tooltip("Сила спирали: чем дальше от игрока, тем сильнее закручено, при подходе раскручивается. 0 - нет.")]
        public float Curl;
        [Tooltip("Ближе этого расстояния спирали нет, м.")]
        [Min(0f)] public float CurlStart;
        [Tooltip("Чем меньше, тем круче спираль сразу за началом, м.")]
        [Min(0.1f)] public float CurlLength;

        [Header("Изгиб коридора")]
        [Tooltip("Насколько коридор уходит вбок, м.")]
        public float BendX;
        [Tooltip("Длина волны изгиба вбок, м.")]
        [Min(0.1f)] public float BendLengthX;
        [Tooltip("Скорость волны изгиба вбок, рад/с.")]
        public float BendSpeedX;
        [Tooltip("Насколько коридор уходит вверх и вниз, м.")]
        public float BendY;
        [Tooltip("Длина волны изгиба вверх и вниз, м.")]
        [Min(0.1f)] public float BendLengthY;
        [Tooltip("Скорость волны изгиба вверх и вниз, рад/с.")]
        public float BendSpeedY;

        [Header("Сечение: ширина, наклон, выгиб")]
        [Tooltip("Насколько коридор сужается и расширяется, доля ширины. Высота меняется обратно, вдвое слабее.")]
        [Range(0f, 0.9f)] public float Squeeze;
        [Tooltip("Длина волны сужения, м.")]
        [Min(0.1f)] public float SqueezeLength;
        [Tooltip("Скорость волны сужения, рад/с.")]
        public float SqueezeSpeed;
        [Tooltip("Насколько стены заваливаются вбок: сдвиг верха на метр высоты, м.")]
        public float Lean;
        [Tooltip("Длина волны наклона, м.")]
        [Min(0.1f)] public float LeanLength;
        [Tooltip("Скорость волны наклона, рад/с.")]
        public float LeanSpeed;
        [Tooltip("Насколько стены выгибаются дугой, м у пола и потолка.")]
        public float Bow;
        [Tooltip("Длина волны выгиба, м.")]
        [Min(0.1f)] public float BowLength;
        [Tooltip("Скорость волны выгиба, рад/с.")]
        public float BowSpeed;

        /// <summary>Прямой мир с готовыми длинами волн и скоростями.</summary>
        public static SpaceWarpShape Straight => new()
        {
            TwistLength = 13f,
            TwistSpeed = 0.35f,
            CurlStart = 3f,
            CurlLength = 4.5f,
            BendLengthX = 21f,
            BendSpeedX = 0.22f,
            BendLengthY = 15f,
            BendSpeedY = 0.18f,
            SqueezeLength = 10f,
            SqueezeSpeed = 0.5f,
            LeanLength = 14f,
            LeanSpeed = 0.3f,
            BowLength = 9f,
            BowSpeed = 0.4f
        };

        /// <summary>Промежуточный изгиб. Если у одного из концов размах нулевой, длина волны сразу берётся у другого: волны не едут.</summary>
        public static SpaceWarpShape Blend(in SpaceWarpShape from, in SpaceWarpShape to, float progress)
        {
            return new SpaceWarpShape
            {
                TwistTurns = Mathf.LerpUnclamped(from.TwistTurns, to.TwistTurns, progress),
                TwistSway = Mathf.LerpUnclamped(from.TwistSway, to.TwistSway, progress),
                TwistLength = BlendLength(from.TwistSway, from.TwistLength, to.TwistSway, to.TwistLength, progress),
                TwistSpeed = Mathf.LerpUnclamped(from.TwistSpeed, to.TwistSpeed, progress),
                Curl = Mathf.LerpUnclamped(from.Curl, to.Curl, progress),
                CurlStart = BlendUsed(from.Curl, from.CurlStart, to.Curl, to.CurlStart, progress),
                CurlLength = BlendLength(from.Curl, from.CurlLength, to.Curl, to.CurlLength, progress),
                BendX = Mathf.LerpUnclamped(from.BendX, to.BendX, progress),
                BendLengthX = BlendLength(from.BendX, from.BendLengthX, to.BendX, to.BendLengthX, progress),
                BendSpeedX = Mathf.LerpUnclamped(from.BendSpeedX, to.BendSpeedX, progress),
                BendY = Mathf.LerpUnclamped(from.BendY, to.BendY, progress),
                BendLengthY = BlendLength(from.BendY, from.BendLengthY, to.BendY, to.BendLengthY, progress),
                BendSpeedY = Mathf.LerpUnclamped(from.BendSpeedY, to.BendSpeedY, progress),
                Squeeze = Mathf.LerpUnclamped(from.Squeeze, to.Squeeze, progress),
                SqueezeLength = BlendLength(from.Squeeze, from.SqueezeLength, to.Squeeze, to.SqueezeLength, progress),
                SqueezeSpeed = Mathf.LerpUnclamped(from.SqueezeSpeed, to.SqueezeSpeed, progress),
                Lean = Mathf.LerpUnclamped(from.Lean, to.Lean, progress),
                LeanLength = BlendLength(from.Lean, from.LeanLength, to.Lean, to.LeanLength, progress),
                LeanSpeed = Mathf.LerpUnclamped(from.LeanSpeed, to.LeanSpeed, progress),
                Bow = Mathf.LerpUnclamped(from.Bow, to.Bow, progress),
                BowLength = BlendLength(from.Bow, from.BowLength, to.Bow, to.BowLength, progress),
                BowSpeed = Mathf.LerpUnclamped(from.BowSpeed, to.BowSpeed, progress)
            };
        }

        private static float BlendUsed(float fromSize, float from, float toSize, float to, float progress)
        {
            if (fromSize == 0f)
            {
                return to;
            }

            return toSize == 0f ? from : Mathf.LerpUnclamped(from, to, progress);
        }

        private static float BlendLength(float fromSize, float from, float toSize, float to, float progress)
        {
            return 1f / BlendUsed(fromSize, 1f / Mathf.Max(from, 0.1f), toSize, 1f / Mathf.Max(to, 0.1f), progress);
        }
    }
}
