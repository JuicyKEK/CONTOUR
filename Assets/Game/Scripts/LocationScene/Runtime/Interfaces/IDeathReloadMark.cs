namespace Game.Scripts.LocationScene.Runtime.Interfaces
{
    /// <summary>
    /// Отметка "игра загружается после смерти игрока". Ставит возврат к последнему сохранению
    /// (IPlayerCheckpointService.ReturnToLastSave), снимает LocationGameStarter в конце следующей загрузки.
    /// </summary>
    public interface IDeathReloadMark
    {
        bool IsDeathReload { get; }

        void SetDeathReload(bool isDeathReload);
    }
}
