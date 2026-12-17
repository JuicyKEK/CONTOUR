using R3;
using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.Fearful
{
    /// <summary>
    /// Монстр, который умирает насовсем, а тело остаётся (Medpunkt_10 после разрыва): сохранение (FearfulDeathStateSaver)
    /// запоминает, что он мёртв и где тело, и при загрузке ставит тело обратно.
    /// </summary>
    public interface INpcDeathState
    {
        ReadOnlyReactiveProperty<bool> IsDead { get; }

        /// <summary>Тело - сразу мёртвое, в этом месте (в осях родителя монстра), без анимации и звука.</summary>
        void RestoreDead(Vector3 localPosition, Quaternion localRotation);
    }
}
