using System;
using R3;

namespace Game.Scripts.SettingsMenu.Core
{
    /// <summary>
    /// Вкладка окна настроек. Окно работает со всеми вкладками одинаково: "Сохранить" и "Назад" общие, а стандартные
    /// настройки каждая вкладка возвращает сама.
    /// </summary>
    public interface ISettingsTab : IDisposable
    {
        ReadOnlyReactiveProperty<bool> HasChanges { get; }

        void Save();

        /// <summary>
        /// Показывает и применяет то, что сохранено.
        /// </summary>
        void Revert();

        /// <summary>
        /// Ставит стандартные значения. Закрепляет их <see cref="Save"/>.
        /// </summary>
        void ResetToDefaults();
    }
}
