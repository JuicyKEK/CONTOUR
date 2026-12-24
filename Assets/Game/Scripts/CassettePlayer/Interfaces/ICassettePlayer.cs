using Game.Scripts.Instructions.Data;
using R3;

namespace Game.Scripts.Instructions.Interfaces
{
    /// <summary>
    /// Состояние кассетного плеера для видов - только чтение. Даёт CassettePlayerController; на него подписаны панель
    /// (CassettePlayerView) и модель плеера в руках (CassettePlayerModelView).
    /// </summary>
    public interface ICassettePlayer
    {
        ReadOnlyReactiveProperty<bool> IsOpen { get; }

        /// <summary>
        /// Кассета, выбранная последней (null - ещё ничего не выбирали).
        /// </summary>
        ReadOnlyReactiveProperty<AudioTapeDefinitionSO> CurrentTape { get; }

        /// <summary>
        /// Кассета играет или перематывается перед началом; false - на паузе или доиграла.
        /// </summary>
        ReadOnlyReactiveProperty<bool> IsPlaying { get; }

        /// <summary>
        /// Сколько проиграно (0..1). Меняется, пока панель открыта; после перемотки приходит, даже если осталось тем же.
        /// </summary>
        ReadOnlyReactiveProperty<float> Progress { get; }
    }
}
