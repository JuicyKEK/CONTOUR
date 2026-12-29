using System;
using UnityEngine;

namespace Game.Scripts.Basement.Runtime.Data
{
    /// <summary>
    /// Как круг расходится по воде.
    /// </summary>
    [Serializable]
    public class WaterRingSettings
    {
        [Tooltip("С какой скоростью круг расходится сначала, м/с. Дальше он замедляется.")]
        [Min(0.05f)] public float Speed = 1.8f;

        [Tooltip("До какого радиуса круг расходится, м.")]
        [Min(0.1f)] public float Reach = 2f;

        [Tooltip("Сколько секунд круг виден.")]
        [Min(0.1f)] public float Life = 2.6f;

        [Tooltip("С какого радиуса круг начинается, м.")]
        [Min(0f)] public float StartRadius = 0.03f;

        [Tooltip("Высота волны обычного шага, м.")]
        [Min(0f)] public float Height = 0.012f;

        [Tooltip("Дальше этого расстояния от камеры шаги кругов не пускают, м.")]
        [Min(1f)] public float MaxDistance = 25f;
    }
}
