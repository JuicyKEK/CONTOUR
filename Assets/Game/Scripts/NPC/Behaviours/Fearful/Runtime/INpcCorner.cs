using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.Fearful
{
    /// <summary>
    /// Что делает пугливый монстр в углу.
    /// </summary>
    public enum NpcCornerKind
    {
        [InspectorName("Выглядывает из-за угла")]
        Peek = 0,

        [InspectorName("Забивается в угол")]
        Cower = 1
    }

    /// <summary>
    /// Угол для пугливого монстра (Medpunkt_10): где и как он стоит, выглядывая (угол стены у него слева), или сидит,
    /// забившись спиной в угол. Ставится на сцене (NpcCornerPoint).
    /// </summary>
    public interface INpcCorner
    {
        NpcCornerKind Kind { get; }

        /// <summary>Поза монстра в углу: положение и поворот корня (может быть вне NavMesh - за торцом стены).</summary>
        Transform Pose { get; }

        /// <summary>Где его головы, когда он выглядывает: отсюда он должен видеть игрока прямой линией.</summary>
        Vector3 LookPoint { get; }
    }
}
