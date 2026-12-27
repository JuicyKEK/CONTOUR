using System;
using UnityEngine;

namespace Game.Scripts.Wheelchair
{
    /// <summary>
    /// Как кресло-каталка едет, когда её катит игрок (WheelchairMotor). Точки - в осях кресла, метры.
    /// </summary>
    [Serializable]
    public class WheelchairMotorSettings
    {
        [Header("Скорость")]
        [Tooltip("Вперёд, м/с (ходьба игрока - 2,5).")]
        [Min(0.1f)] public float ForwardSpeed = 1.3f;
        [Tooltip("Назад, м/с.")]
        [Min(0.1f)] public float BackwardSpeed = 0.9f;
        [Tooltip("Поворот, градусов в секунду: одинаковый на месте, на ходу и задним ходом.")]
        [Min(1f)] public float TurnSpeed = 45f;
        [Tooltip("За сколько секунд набирает полную скорость и останавливается.")]
        [Min(0.01f)] public float AccelerationSeconds = 0.35f;

        [Header("Точки кресла")]
        [Tooltip("Где стоит игрок, пока катит: z от середины кресла.")]
        public float StandZ = -0.8f;
        [Tooltip("Касание пола задним колесом: x (второе - зеркально) и z. Вокруг середины этой оси кресло поворачивается.")]
        public Vector2 RearWheel = new(0.272f, -0.1f);
        [Tooltip("Касание пола передним колесом: x (второе - зеркально) и z.")]
        public Vector2 FrontWheel = new(0.205f, 0.285f);

        [Header("Препятствия и пол")]
        [Tooltip("Какие слои останавливают кресло и считаются полом.")]
        public LayerMask ObstacleMask = ~(1 << 2);
        [Tooltip("Перепад пола больше этого (м) или дыра под колесом или под игроком - туда не едет.")]
        [Min(0f)] public float MaxFloorStep = 0.06f;
        [Tooltip("Ехали не медленнее этого (м/с) и встали - удар.")]
        [Min(0f)] public float BumpSpeed = 0.8f;
        [Tooltip("Тело игрока отстало от места за ручками больше чем на столько (м) - кресло возвращается к нему.")]
        [Min(0f)] public float MaxBodyLag = 0.03f;
        [Tooltip("Тело игрока оказалось дальше этого (м) - его куда-то перенесли, кресло больше не держит.")]
        [Min(0.1f)] public float LostBodyDistance = 0.6f;
    }
}
