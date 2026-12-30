namespace Game.Scripts.PlayerHands.Runtime.Data
{
    /// <summary>
    /// Что руки игрока делают с предметом.
    /// </summary>
    public enum HandsGraspPhase
    {
        /// <summary>Рук на предмете нет: ещё не брались, отпустили или руки заняло другое.</summary>
        Free = 0,
        /// <summary>Тянутся к предмету.</summary>
        Reaching = 1,
        /// <summary>Держатся.</summary>
        Touching = 2
    }
}