namespace Game.Scripts.Pickup
{
    /// <summary>
    /// Как контроллеру подбора (PickupObject) убрать подобранный предмет со сцены. Даёт вид, который его прячет
    /// (PickupHideView): он знает, сколько ещё доигрывает звук. Нет такого вида - предмет остаётся на месте.
    /// </summary>
    public interface IPickupRemoval
    {
        /// <summary>Через сколько секунд после подбора убрать объект.</summary>
        float RemoveDelay { get; }

        /// <summary>true - удалить объект, false - только выключить.</summary>
        bool IsDestroyOnRemove { get; }
    }
}
