using System;
using UnityEngine;

namespace Game.Scripts.Basement.Runtime.Data
{
    /// <summary>
    /// Живая вода вокруг игрока: как тело и ноги её толкают и как долго она успокаивается.
    /// </summary>
    [Serializable]
    public class LiveWaterSettings
    {
        [Header("Тело толкает воду")]
        [Tooltip("Шаг: какую часть скорости тела берёт вода у ног. Больше - выше вал впереди и клин по бокам.")]
        [Range(0f, 1f)] public float BodyShare = 0.32f;
        [Tooltip("Бег: то же.")]
        [Range(0f, 1f)] public float RunShare = 0.21f;
        [Tooltip("Как быстро вода догоняет тело, 1/с.")]
        [Min(0f)] public float BodyGrip = 9f;
        [Tooltip("Радиус тела в воде, м.")]
        [Range(0.15f, 0.6f)] public float BodyRadius = 0.28f;

        [Header("Ноги")]
        [Tooltip("Бугор воды перед идущей ногой, м.")]
        [Range(0f, 0.1f)] public float LegHeight = 0.045f;
        [Tooltip("Радиус ноги в воде, м.")]
        [Range(0.06f, 0.25f)] public float LegRadius = 0.1f;
        [Tooltip("Глубина ямки от обычного шага, м. Умножается на силу круга (Walk, Sprint, Crouch, Landing).")]
        [Range(0f, 0.1f)] public float StepDepth = 0.02f;
        [Tooltip("Насколько впереди тела ступает нога, м.")]
        [Range(0f, 0.8f)] public float FootAhead = 0.3f;
        [Tooltip("Насколько в стороне от середины тела ступает нога, м.")]
        [Range(0f, 0.4f)] public float FootSide = 0.13f;
        [Tooltip("Разброс места, силы и размера каждого шага. 0 - все шаги одинаковые.")]
        [Range(0f, 1f)] public float Variety = 0.6f;

        [Header("Как вода успокаивается")]
        [Tooltip("Глубина воды для расчёта, м: чем глубже, тем быстрее бежит вал. При 0,9 он идёт чуть впереди шагающего. Для бега расчёт " +
                 "сам берёт глубже, иначе вал остался бы у ног и бегущий его не видел бы.")]
        [Range(0.1f, 1.5f)] public float Depth = 0.9f;
        [Tooltip("За сколько секунд течение слабеет втрое.")]
        [Min(0.1f)] public float FlowFade = 1.1f;
        [Tooltip("За сколько секунд вал слабеет втрое.")]
        [Min(0.1f)] public float LevelFade = 2.5f;
        [Tooltip("Затухание ряби от ног, 1/с.")]
        [Min(0f)] public float RippleDamping = 0.7f;
        [Tooltip("Вязкость, м2/с: сглаживает самые мелкие волны.")]
        [Range(0f, 0.005f)] public float Viscosity = 0.0006f;
        [Tooltip("За сколько секунд оседает поднятая муть.")]
        [Min(0.1f)] public float MudFade = 6f;
        [Tooltip("За сколько секунд сходит взбитый след.")]
        [Min(0.1f)] public float ChopFade = 2.2f;

        [Header("Стены")]
        [Tooltip("Слои, от коллайдеров которых вода отражается. Игрок, монстры и предметы с Rigidbody не считаются.")]
        public LayerMask Walls = 1;
        [Tooltip("Сколько клеток (10 см) проверять за кадр, когда рядом всё уже известно: так вода замечает открытую дверь " +
                 "и передвинутую стену.")]
        [Range(16, 512)] public int ChecksPerFrame = 96;
    }
}
