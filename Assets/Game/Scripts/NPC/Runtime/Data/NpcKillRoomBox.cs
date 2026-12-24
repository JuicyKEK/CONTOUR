using System;
using UnityEngine;

namespace Game.Scripts.NPC.Runtime.Data
{
    /// <summary>
    /// Коробка места под убийство от корня бота в убийстве, по его повороту (NpcShelfHuntState): поперёк - Width, по длине -
    /// от From Z до To Z (вперёд - плюс, назад - минус), по высоте - от From Y до To Y над полом.
    /// </summary>
    [Serializable]
    public struct NpcKillRoomBox
    {
        [Tooltip("Ширина (м) поперёк её поворота в убийстве (по оси лежащего игрока).")]
        [Min(0f)] public float Width;

        [Tooltip("Откуда по длине (м) от её корня в убийстве: вперёд - плюс, назад - минус (например -1,5 - на 1,5 м позади).")]
        public float FromZ;

        [Tooltip("Докуда по длине (м) от её корня в убийстве: вперёд - плюс, назад - минус.")]
        public float ToZ;

        [Tooltip("Низ (м) над полом.")]
        public float FromY;

        [Tooltip("Верх (м) над полом.")]
        public float ToY;

        /// <summary>Середина от корня (в его повороте).</summary>
        public Vector3 Center => new Vector3(0f, (FromY + ToY) * 0.5f, (FromZ + ToZ) * 0.5f);

        /// <summary>Половины размеров.</summary>
        public Vector3 HalfExtents => new Vector3(Width * 0.5f, Mathf.Abs(ToY - FromY) * 0.5f, Mathf.Abs(ToZ - FromZ) * 0.5f);

        public static NpcKillRoomBox Make(float width, float fromZ, float toZ, float fromY, float toY)
        {
            return new NpcKillRoomBox { Width = width, FromZ = fromZ, ToZ = toZ, FromY = fromY, ToY = toY };
        }
    }
}
