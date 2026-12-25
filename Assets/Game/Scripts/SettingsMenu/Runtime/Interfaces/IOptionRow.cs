using System.Collections.Generic;
using R3;

namespace Game.Scripts.SettingsMenu.Core
{
    /// <summary>
    /// Строка с выбором одного значения из списка.
    /// </summary>
    public interface IOptionRow
    {
        string Title { get; }
        ReadOnlyReactiveProperty<IReadOnlyList<string>> Options { get; }
        ReadOnlyReactiveProperty<int> SelectedIndex { get; }
        ReadOnlyReactiveProperty<bool> IsVisible { get; }
        ReadOnlyReactiveProperty<bool> IsInteractable { get; }

        /// <summary>
        /// Выбор игрока.
        /// </summary>
        void Choose(int index);
    }
}
