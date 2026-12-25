namespace Game.Scripts.Player.Runtime.Interfaces
{
    /// <summary>
    /// Игрок катит объект: от BeginPush до EndPush он идёт только туда, куда его ведёт <see cref="IPlayerPushTarget"/>.
    /// Открытая панель и запрет движения катание прерывают, но не заканчивают.
    /// </summary>
    public interface IPlayerPush
    {
        void BeginPush(IPlayerPushTarget target);
        void EndPush();
    }
}
