namespace Game.Scripts.NPC.Runtime.Interfaces
{
    /// <summary>Профиль анимаций бота, у которого бег в аниматоре подстраивается под скорость (NpcAnimatorDriver).</summary>
    public interface INpcRunAnimationSpeed
    {
        /// <summary>Скорость клипа бега, м/с при масштабе бота 1. 0 - бег играет как есть.</summary>
        float RunClipSpeed { get; }
    }
}
