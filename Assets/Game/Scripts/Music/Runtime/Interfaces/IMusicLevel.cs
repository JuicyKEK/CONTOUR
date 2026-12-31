using Game.Scripts.Music.Data;
using R3;

namespace Game.Scripts.Music.Interfaces
{
    /// <summary>
    /// Какой уровень музыки нужен игре сейчас. Даёт MusicLevelController; звук и условия сюжета только читают.
    /// </summary>
    public interface IMusicLevel
    {
        ReadOnlyReactiveProperty<MusicLevel> Level { get; }
    }
}
