namespace Game.Scripts.SettingsMenu.Core
{
    public interface ISettingsStorage<TData> where TData : class
    {
        bool TryRead(out TData data);

        bool TryWrite(TData data);
    }
}
