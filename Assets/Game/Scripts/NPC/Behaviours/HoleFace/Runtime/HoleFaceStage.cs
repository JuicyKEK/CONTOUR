using System;
using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.HoleFace
{
    /// <summary>
    /// Ступень нарастания HoleFace: каким он становится, когда игрок положил на стол очередной букет.
    /// </summary>
    [Serializable]
    public struct HoleFaceStage
    {
        [Tooltip("Доля первого и второго времени (1 - полное, 0.8 - на 20% короче). Подозрение сокращает уже её.")]
        [Range(0.1f, 1f)] public float WindowScale;

        [Tooltip("С какой скоростью крадётся к игроку, м/с. Анимация ходьбы рассчитана примерно на 0.37 м/с.")]
        [Min(0.05f)] public float ApproachSpeed;

        [Tooltip("С какой вероятностью в обходе идёт к точке маршрута, ближайшей к игроку.")]
        [Range(0f, 1f)] public float NearPlayerChance;

        [Tooltip("Скорость погони, м/с. Игрок бежит 5: быстрее - от бота не убежать.")]
        [Min(0.1f)] public float ChaseSpeed;
    }
}
