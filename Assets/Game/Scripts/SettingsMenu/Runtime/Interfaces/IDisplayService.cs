using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace Game.Scripts.SettingsMenu.Core
{
    /// <summary>
    /// Мониторы, их разрешения и окно игры.
    /// </summary>
    public interface IDisplayService
    {
        IReadOnlyList<DisplayInfo> GetDisplays();

        /// <summary>
        /// Монитор, на котором сейчас окно игры.
        /// </summary>
        DisplayInfo GetCurrentDisplay();

        /// <summary>
        /// Разрешения для монитора, от большего к меньшему. Первое - разрешение самого монитора.
        /// </summary>
        IReadOnlyList<Vector2Int> GetResolutions(DisplayInfo display);

        UniTask ApplyAsync(DisplayInfo display, Vector2Int resolution, FullScreenMode mode, CancellationToken token);
    }
}
