using R3;

namespace Game.Scripts.Audio.Footsteps
{
    /// <summary>
    /// Шаги игрока: событие на каждый прозвучавший шаг. Даёт PlayerFootsteps.
    /// </summary>
    public interface IPlayerSteps
    {
        Observable<PlayerStep> Stepped { get; }
    }
}
