namespace Game.Scripts.InfectionZone.Runtime.Interfaces
{
    /// <summary>
    /// Уровень заражения зоны по её Id: зона на сцене - её текущий уровень, сцена зоны не загружена - последний
    /// известный (запомненный при выгрузке или из сохранения).
    /// </summary>
    public interface IInfectionLevelQuery
    {
        /// <summary>
        /// false - уровня зоны с таким Id нет ни на сцене, ни в памяти, ни в сохранении.
        /// </summary>
        bool TryGetLevel(string zoneId, out float level);
    }
}
