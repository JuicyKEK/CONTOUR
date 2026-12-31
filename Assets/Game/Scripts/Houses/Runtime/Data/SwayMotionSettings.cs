using System;
using UnityEngine;

namespace Game.Scripts.Houses.Runtime.Data
{
    /// <summary>
    /// Как качается один дом на цепях.
    /// </summary>
    [Serializable]
    public class SwayMotionSettings
    {
        [Tooltip("Секунд на одно качание туда и обратно.")]
        [Min(0.5f)] public float Period = 5f;
        [Tooltip("За сколько секунд после удара размах падает до десятой части.")]
        [Min(0.5f)] public float DecaySeconds = 20f;
        [Tooltip("Секунд на один поворот вокруг вертикали туда и обратно.")]
        [Min(0.5f)] public float TwistPeriod = 7f;

        [Header("Лёгкая качка, всегда")]
        [Tooltip("На сколько градусов дом качается сам, без ударов.")]
        [Min(0f)] public float BreezeDegrees = 0.35f;
        [Tooltip("На сколько градусов он при этом поворачивается вокруг вертикали.")]
        [Min(0f)] public float BreezeTwistDegrees = 0.2f;
        [Tooltip("Секунд на одно лёгкое качание.")]
        [Min(0.5f)] public float BreezePeriod = 6.5f;
    }
}
