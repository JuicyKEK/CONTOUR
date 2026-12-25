using System;
using UnityEngine;

namespace Game.Scripts.Wheelchair
{
    /// <summary>
    /// Как меняется настроение монстра в кресле, пока его никто не держит (WheelchairTemper).
    /// </summary>
    [Serializable]
    public class WheelchairMoodSettings
    {
        [Tooltip("Игрок ближе этого, м - монстр раздражён.")]
        [Min(0f)] public float IrritateDistance = 2.5f;
        [Tooltip("Игрок дальше этого, м - успокаивается.")]
        [Min(0f)] public float CalmDistance = 3.5f;
        [Tooltip("Успокаивается не раньше чем через столько секунд после того, как разозлился.")]
        [Min(0f)] public float MinIrritatedSeconds = 3f;
        [Tooltip("Игрок рядом дольше этого, секунды - монстр кричит.")]
        [Min(0f)] public float ScreamAfterSeconds = 6f;
        [Tooltip("Сколько секунд кричит - длина клипа Scream.")]
        [Min(0.1f)] public float ScreamSeconds = 3.8f;
        [Tooltip("От начала одного крика до следующего - не меньше стольких секунд.")]
        [Min(0f)] public float ScreamInterval = 20f;
    }
}
