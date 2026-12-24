namespace Game.Scripts.NPC.Runtime.Interfaces
{
    /// <summary>
    /// Во сколько раз бот меняет время, которое даёт игроку пройти проверку (NpcCheckWindow): 1 - полное, меньше - короче.
    /// </summary>
    public interface INpcWindowScale
    {
        float WindowScale { get; }
    }
}
