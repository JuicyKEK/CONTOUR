using Game.Scripts.Music.Data;

namespace Game.Scripts.Music.Interfaces
{
    /// <summary>
    /// Аплифтер - нарастание перед входом нового слоя. Когда ему звучать, решает MusicLayerPlanner.
    /// </summary>
    public interface IMusicRiser
    {
        /// <summary>За сколько тактов до входа слоя он начинается. 0 - у этого уровня аплифтера нет.</summary>
        int GetBars(MusicLevel level);

        /// <summary>Длина звука, секунды.</summary>
        double GetSeconds(MusicLevel level);

        void Schedule(MusicLevel level, double startTime);

        /// <summary>Уровень упал раньше, чем вошёл слой: аплифтер смолкает.</summary>
        void Cancel();
    }
}
