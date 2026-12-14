using R3;

namespace Game.Scripts.HandsBouquet
{
    /// <summary>
    /// Сцена захвата, которую ведёт HandsBouquetController, - для видов букета (HandsBouquetSoundView).
    /// </summary>
    public interface IHandsBouquetScene
    {
        ReadOnlyReactiveProperty<HandsBouquetPhase> Phase { get; }

        /// <summary>
        /// Сколько секунд идёт фаза - время её клипа (у бега клип повторяется, а время идёт дальше).
        /// </summary>
        float PhaseTime { get; }
    }
}
