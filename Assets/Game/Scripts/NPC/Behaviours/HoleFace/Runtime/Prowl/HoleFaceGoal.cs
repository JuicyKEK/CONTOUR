namespace Game.Scripts.NPC.Behaviours.HoleFace
{
    /// <summary>
    /// Зачем HoleFace идёт туда, куда идёт (HoleFaceProwl).
    /// </summary>
    public enum HoleFaceGoal
    {
        /// <summary>Ходит неподалёку от игрока.</summary>
        Near,

        /// <summary>Уходит к дальней точке маршрута.</summary>
        Away,

        /// <summary>Идёт туда, откуда видно игрока.</summary>
        Sight,

        /// <summary>Подходит к самому игроку.</summary>
        Visit
    }
}
