using System;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace Game.Scripts.SettingsMenu.Core
{
    /// <summary>
    /// Место, в котором автоподбор меряет время кадра.
    /// </summary>
    public interface IAutotunePlace
    {
        /// <summary>
        /// Загружает место и включает в нём камеру. Если место загрузить нельзя - исключение.
        /// </summary>
        /// <param name="onProgress">Ход загрузки, от 0 до 1.</param>
        UniTask OpenAsync(Action<float> onProgress, CancellationToken token);

        /// <summary>
        /// Возвращает всё как было. Нужно и после отменённого или неудачного <see cref="OpenAsync"/>.
        /// </summary>
        UniTask CloseAsync();
    }
}
