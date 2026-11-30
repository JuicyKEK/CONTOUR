using JuicyDI;

namespace GBS
{
    /// <summary>
    /// Доступ к состоянию сюжета (<see cref="IStoryState"/>) из геймплейного кода, которому сюжет
    /// не обязателен: на сцене может не быть GBSStarter (тестовые сцены) -
    /// тогда вызовы просто ничего не делают. Компоненты, которые без сюжета не имеют смысла,
    /// получают IStoryState через [Inject].
    /// </summary>
    public static class StorySignals
    {
        public static IStoryState Current => BinController.GetContext()?.GetBean<IStoryState>();

        public static void Raise(string key)
        {
            if (!string.IsNullOrEmpty(key))
            {
                Current?.RaiseSignal(key);
            }
        }

        public static void SetFlag(string key, bool value)
        {
            if (!string.IsNullOrEmpty(key))
            {
                Current?.SetFlag(key, value);
            }
        }
    }
}
